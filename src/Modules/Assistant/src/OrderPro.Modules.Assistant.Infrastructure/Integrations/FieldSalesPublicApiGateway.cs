using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.FieldSales.PublicApi;

namespace OrderPro.Modules.Assistant.Infrastructure.Http;

internal sealed class FieldSalesPublicApiGateway(IFieldSalesVisitApi visits, IHttpContextAccessor accessor)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Result<string>> SendAsync(string method, string path, string bearer, string? jsonBody,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!TryActor(bearer, out Guid subjectId))
        {
            return Result.Failure<string>(AssistantHttpStatus.Map("Assistant.FieldSales", 401));
        }

        if (string.Equals(method, "GET", StringComparison.OrdinalIgnoreCase) && path == "v1/fieldsales/weekly-plans")
        {
            Result<FieldSalesWeeklyPlan> result = await visits.GetWeeklyPlansAsync(subjectId, cancellationToken);
            return result.IsFailure ? Fail(result.Error) : JsonSerializer.Serialize(result.Value, Json);
        }

        if (string.Equals(method, "POST", StringComparison.OrdinalIgnoreCase) && path == "v1/fieldsales/visits/complete")
        {
            CompleteBody? request;
            try
            {
                request = JsonSerializer.Deserialize<CompleteBody>(jsonBody ?? "", Json);
            }
            catch (JsonException)
            {
                return Result.Failure<string>(AssistantErrors.Invalid);
            }

            if (request is null)
            {
                return Result.Failure<string>(AssistantErrors.Invalid);
            }

            Result<FieldSalesVisitCompletion> result = await visits.CompleteVisitAsync(subjectId, request.VisitId,
                request.Outcome ?? string.Empty, request.Note, request.AssistedOrderId, cancellationToken);
            return result.IsFailure ? Fail(result.Error) : JsonSerializer.Serialize(result.Value, Json);
        }

        return Result.Failure<string>(AssistantErrors.Invalid);
    }

    private bool TryActor(string bearer, out Guid subjectId)
    {
        subjectId = Guid.Empty;
        if (accessor.HttpContext is not { User.Identity.IsAuthenticated: true } context)
        {
            return false;
        }

        string header = context.Request.Headers.Authorization.ToString();
        return header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(bearer)
            && string.Equals(header["Bearer ".Length..].Trim(), bearer.Trim(), StringComparison.Ordinal)
            && Guid.TryParse(context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? context.User.FindFirst("sub")?.Value, out subjectId)
            && subjectId != Guid.Empty;
    }

    private static Result<string> Fail(Error error) => Result.Failure<string>(AssistantHttpStatus.Map("Assistant.FieldSales", error.Type switch
    {
        ErrorType.Validation or ErrorType.Problem => 400,
        ErrorType.NotFound => 404,
        ErrorType.Conflict => 409,
        ErrorType.Unauthorized => 401,
        ErrorType.Forbidden => 403,
        _ => 500
    }));

    private sealed record CompleteBody(Guid VisitId, string? Outcome, string? Note, Guid? AssistedOrderId);
}
