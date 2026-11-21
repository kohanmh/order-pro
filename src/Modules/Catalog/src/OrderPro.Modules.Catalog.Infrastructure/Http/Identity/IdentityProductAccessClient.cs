using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;

namespace OrderPro.Modules.Catalog.Infrastructure.Http.Identity;

internal sealed class IdentityProductAccessClient(
    HttpClient httpClient,
    IOptions<CatalogIdentityOptions> options) : IUserProductAccess
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<Result<ProductCategoryGrant>> GetAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(options.Value.InternalApiKey) || httpClient.BaseAddress is null)
        {
            return new ProductCategoryGrant(false, []);
        }
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"v1/identity/internal/users/{userId:D}/product-categories");
        using HttpResponseMessage response = await httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return new ProductCategoryGrant(true, []);
        }

        GrantBody? body = await response.Content.ReadFromJsonAsync<GrantBody>(JsonOptions, cancellationToken);
        if (body is null)
        {
            return new ProductCategoryGrant(true, []);
        }

        return new ProductCategoryGrant(body.Restricted, body.CategoryIds ?? []);
    }

    private sealed record GrantBody(bool Restricted, Guid[]? CategoryIds);
}
