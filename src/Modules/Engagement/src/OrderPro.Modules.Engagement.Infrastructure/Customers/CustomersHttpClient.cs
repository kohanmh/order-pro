using OrderPro.Modules.Engagement.Domain;
using OrderPro.Modules.Engagement.Domain.PushCampaigns;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Customers;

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

    public Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(
        IReadOnlyList<Guid> customerIds,
        string accessToken,
        CancellationToken cancellationToken = default) =>
        GetNamesByIdsAsync("v1/customers/by-ids", customerIds, accessToken, cancellationToken);

    public Task<IReadOnlyDictionary<Guid, string>> GetStoreCategoryNamesAsync(
        IReadOnlyList<Guid> storeCategoryIds,
        string accessToken,
        CancellationToken cancellationToken = default) =>
        GetNamesByIdsAsync("v1/store-categories/by-ids", storeCategoryIds, accessToken, cancellationToken);

    public Task<IReadOnlyDictionary<Guid, string>> GetCustomerCategoryNamesAsync(
        IReadOnlyList<Guid> customerCategoryIds,
        string accessToken,
        CancellationToken cancellationToken = default) =>
        GetNamesByIdsAsync("v1/customer-categories/by-ids", customerCategoryIds, accessToken, cancellationToken);

    private async Task<IReadOnlyDictionary<Guid, string>> GetNamesByIdsAsync(
        string relativeUrl,
        IReadOnlyList<Guid> ids,
        string accessToken,
        CancellationToken cancellationToken)
    {
        Guid[] distinct = ids.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (distinct.Length == 0 || string.IsNullOrWhiteSpace(accessToken) || httpClient.BaseAddress is null)
        {
            return new Dictionary<Guid, string>();
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, relativeUrl)
        {
            Content = JsonContent.Create(new { ids = distinct }, options: JsonOptions)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        try
        {
            using HttpResponseMessage response = await httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return new Dictionary<Guid, string>();
            }

            NamedIdDto[] items =
                await response.Content.ReadFromJsonAsync<NamedIdDto[]>(JsonOptions, cancellationToken) ?? [];
            return items
                .Where(item => item.Id != Guid.Empty)
                .GroupBy(item => item.Id)
                .ToDictionary(group => group.Key, group => group.First().Name ?? string.Empty);
        }
        catch (HttpRequestException)
        {
            return new Dictionary<Guid, string>();
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new Dictionary<Guid, string>();
        }
        catch (JsonException)
        {
            return new Dictionary<Guid, string>();
        }
    }

    private sealed record UserIdsBody(Guid[]? UserIds);

    private sealed record NamedIdDto(Guid Id, string? Name);
}
