using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.SalesAi.PublicApi.FieldSales;

namespace OrderPro.Modules.Assistant.Infrastructure.Http;

internal sealed class SalesAiPublicApiGateway(IServiceScopeFactory scopes, IHttpContextAccessor accessor)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Result<string>> SendAsync(string method, string path, string bearer, string? jsonBody,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (accessor.HttpContext is not { User.Identity.IsAuthenticated: true } context ||
            !context.Request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(context.Request.Headers.Authorization.ToString()["Bearer ".Length..].Trim(), bearer.Trim(), StringComparison.Ordinal))
        {
            return Result.Failure<string>(AssistantHttpStatus.Map("Assistant.SalesAi", 401));
        }
        string[] pair = path.Split('?', 2);
        if (!pair[0].StartsWith("v1/sales-ai/", StringComparison.Ordinal))
        {
            return Result.Failure<string>(AssistantErrors.Invalid);
        }
        string[] segments = pair[0]["v1/sales-ai/".Length..].Split('/');
        Dictionary<string, Microsoft.Extensions.Primitives.StringValues> parameters = QueryHelpers.ParseQuery(pair.Length == 2 ? pair[1] : "");
        Guid customer = Guid.TryParse(parameters.GetValueOrDefault("customerId"), out Guid parsedCustomer) ? parsedCustomer : Guid.Empty;
        Guid store = Guid.TryParse(parameters.GetValueOrDefault("storeId"), out Guid parsedStore) ? parsedStore : Guid.Empty;
        int page = int.TryParse(parameters.GetValueOrDefault("page"), CultureInfo.InvariantCulture, out int pageValue) ? pageValue : 1;
        int pageSize = int.TryParse(parameters.GetValueOrDefault("pageSize"), CultureInfo.InvariantCulture, out int sizeValue) ? sizeValue : 10;
        DateOnly? day = DateOnly.TryParse(parameters.GetValueOrDefault("day"), CultureInfo.InvariantCulture, out DateOnly date) ? date : null;
        Guid id = segments.Length >= 2 && Guid.TryParse(segments[1], out Guid parsed) ? parsed : Guid.Empty;
        await using AsyncServiceScope scope = scopes.CreateAsyncScope();
        ISalesAiFieldSalesApi api = scope.ServiceProvider.GetRequiredService<ISalesAiFieldSalesApi>();
        Result<string> result;
        try
        {
            if (string.Equals(method, "GET", StringComparison.OrdinalIgnoreCase))
            {
                result = segments switch
                {
                    ["opportunities"] => await api.ListOpportunitiesAsync(customer, store, cancellationToken),
                    ["offers"] => await api.ListOffersAsync(customer, store, page, pageSize, cancellationToken),
                    ["policies"] => await api.ListPoliciesAsync(cancellationToken),
                    ["visits", _] when id != Guid.Empty => await api.GetVisitAsync(id, customer, store, cancellationToken),
                    ["visits"] => await api.ListVisitsAsync(customer, store, page, pageSize, cancellationToken),
                    ["briefings"] => await api.ListBriefingsAsync(page, pageSize, day, cancellationToken),
                    _ => Result.Failure<string>(AssistantErrors.Invalid)
                };
            }
            else if (string.Equals(method, "POST", StringComparison.OrdinalIgnoreCase))
            {
                if (segments is ["opportunities"])
                {
                    SalesAiOpportunityRequest? body = JsonSerializer.Deserialize<SalesAiOpportunityRequest>(jsonBody ?? "", Json);
                    result = body is null ? Result.Failure<string>(AssistantErrors.Invalid) : await api.CreateOpportunityAsync(body, cancellationToken);
                }
                else if (segments is ["offers"])
                {
                    SalesAiOfferRequest? body = JsonSerializer.Deserialize<SalesAiOfferRequest>(jsonBody ?? "", Json);
                    result = body is null ? Result.Failure<string>(AssistantErrors.Invalid) : await api.CreateOfferAsync(body, cancellationToken);
                }
                else
                {
                    ScopeBody? body = JsonSerializer.Deserialize<ScopeBody>(jsonBody ?? "", Json);
                    if (body is null || id == Guid.Empty)
                    {
                        return Result.Failure<string>(AssistantErrors.Invalid);
                    }
                    result = segments switch
                    {
                        ["offers", _, "apply"] => await api.ApplyOfferAsync(id, body.CustomerId, body.StoreId, body.IdempotencyKey, cancellationToken),
                        ["offers", _, "reject"] => await api.RejectOfferAsync(id, body.CustomerId, body.StoreId, cancellationToken),
                        ["visits", _, "complete"] => await api.CompleteVisitAsync(id, body.CustomerId, body.StoreId, cancellationToken),
                        ["visits", _, "prepare-draft"] => await api.PrepareVisitDraftAsync(id, body.CustomerId, body.StoreId, body.BriefingId, cancellationToken),
                        _ => Result.Failure<string>(AssistantErrors.Invalid)
                    };
                }
            }
            else
            {
                return Result.Failure<string>(AssistantErrors.Invalid);
            }
        }
        catch (JsonException)
        {
            return Result.Failure<string>(AssistantErrors.Invalid);
        }
        return result.IsSuccess ? result : Result.Failure<string>(AssistantHttpStatus.Map("Assistant.SalesAi", result.Error.Type switch
        {
            ErrorType.Validation or ErrorType.Problem => 400,
            ErrorType.NotFound => 404,
            ErrorType.Conflict => 409,
            ErrorType.Unauthorized => 401,
            ErrorType.Forbidden => 403,
            _ => 500
        }));
    }

    private sealed record ScopeBody(Guid CustomerId, Guid StoreId, string? IdempotencyKey, Guid? BriefingId);
}