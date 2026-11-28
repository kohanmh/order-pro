using OrderPro.Modules.Identity.Domain.Users;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Catalog;

namespace OrderPro.Modules.Identity.Infrastructure.Catalog;

internal sealed class HttpCatalogCategoryLookup(HttpClient httpClient) : ICatalogCategoryLookup
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Result<IReadOnlyList<UserProductCategoryResponse>>> GetByIdsAsync(
        IReadOnlyList<Guid> categoryIds,
        string accessToken,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(accessToken) || httpClient.BaseAddress is null)
        {
            return Result.Failure<IReadOnlyList<UserProductCategoryResponse>>(
                UserErrors.ProductCategoryCatalogUnavailable);
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "v1/catalog/categories/by-ids")
        {
            Content = JsonContent.Create(new { ids = categoryIds })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        try
        {
            using HttpResponseMessage response = await httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<IReadOnlyList<UserProductCategoryResponse>>(
                    UserErrors.ProductCategoryCatalogUnavailable);
            }

            UserProductCategoryResponse[] items =
                await response.Content.ReadFromJsonAsync<UserProductCategoryResponse[]>(Json, cancellationToken)
                ?? [];
            return items;
        }
        catch (HttpRequestException)
        {
            return Result.Failure<IReadOnlyList<UserProductCategoryResponse>>(
                UserErrors.ProductCategoryCatalogUnavailable);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<IReadOnlyList<UserProductCategoryResponse>>(
                UserErrors.ProductCategoryCatalogUnavailable);
        }
    }
}
