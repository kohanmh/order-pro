using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Customers;
using OrderPro.Modules.Engagement.Domain;
using OrderPro.Modules.Engagement.Domain.Campaigns;

namespace OrderPro.Modules.Engagement.Infrastructure.Customers;

internal sealed class CustomersHttpClient(HttpClient httpClient) : ICustomersClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<Result> ValidateCampaignCategoriesAsync(
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        string accessToken,
        CancellationToken cancellationToken = default)
    {
        if (customerCategoryIds.Count == 0 && storeCategoryIds.Count == 0)
        {
            return Result.Success();
        }

        if (string.IsNullOrWhiteSpace(accessToken))
        {
            return Result.Failure(EngagementErrors.AccessTokenRequired);
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "v1/campaign-category-validation");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Content = JsonContent.Create(
            new { customerCategoryIds, storeCategoryIds },
            options: JsonOptions);

        HttpResponseMessage response;
        try
        {
            response = await httpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
        }
        catch (HttpRequestException)
        {
            return Result.Failure(EngagementErrors.CustomersUnavailable);
        }

        using (response)
        {
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                return Result.Failure(EngagementErrors.AccessTokenRequired);
            }

            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure(EngagementErrors.CustomersUnavailable);
            }

            CampaignCategoryValidationResponse? payload;
            try
            {
                payload = await response.Content.ReadFromJsonAsync<CampaignCategoryValidationResponse>(
                    JsonOptions,
                    cancellationToken);
            }
            catch (JsonException)
            {
                return Result.Failure(EngagementErrors.CustomersUnavailable);
            }
            catch (NotSupportedException)
            {
                return Result.Failure(EngagementErrors.CustomersUnavailable);
            }

            if (payload is null)
            {
                return Result.Failure(EngagementErrors.CustomersUnavailable);
            }

            return payload.IsValid
                ? Result.Success()
                : Result.Failure(CampaignErrors.CategoryValidationFailed);
        }
    }

    public async Task<Result<IReadOnlyList<Guid>>> ResolveUserIdsAsync(
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        string accessToken,
        CancellationToken cancellationToken = default)
    {
        if (customerCategoryIds.Count == 0 && storeCategoryIds.Count == 0)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        if (string.IsNullOrWhiteSpace(accessToken))
        {
            return Result.Failure<IReadOnlyList<Guid>>(EngagementErrors.AccessTokenRequired);
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "v1/campaign-users");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Content = JsonContent.Create(
            new { customerCategoryIds, storeCategoryIds },
            options: JsonOptions);

        HttpResponseMessage response;
        try
        {
            response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (HttpRequestException)
        {
            return Result.Failure<IReadOnlyList<Guid>>(EngagementErrors.CustomersUnavailable);
        }

        using (response)
        {
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                return Result.Failure<IReadOnlyList<Guid>>(EngagementErrors.AccessTokenRequired);
            }

            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<IReadOnlyList<Guid>>(EngagementErrors.CustomersUnavailable);
            }

            UserIdsBody? payload;
            try
            {
                payload = await response.Content.ReadFromJsonAsync<UserIdsBody>(JsonOptions, cancellationToken);
            }
            catch (JsonException)
            {
                return Result.Failure<IReadOnlyList<Guid>>(EngagementErrors.CustomersUnavailable);
            }

            return Result.Success<IReadOnlyList<Guid>>(payload?.UserIds ?? []);
        }
    }

    private sealed record UserIdsBody(Guid[]? UserIds);
}
