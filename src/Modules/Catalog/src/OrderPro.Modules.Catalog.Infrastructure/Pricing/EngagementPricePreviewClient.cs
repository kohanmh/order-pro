using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Pricing;

namespace OrderPro.Modules.Catalog.Infrastructure.Pricing;

internal sealed class EngagementPricePreviewClient(
    HttpClient httpClient,
    IOptions<CatalogEngagementOptions> options) : IProductPricePreview
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Result<IReadOnlyList<CatalogPricePreviewResult>>> PreviewManyAsync(
        IReadOnlyList<CatalogPricePreviewItem> items,
        Guid? customerId,
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        Guid? vendorId,
        CancellationToken cancellationToken)
    {
        if (items.Count == 0)
        {
            return Array.Empty<CatalogPricePreviewResult>();
        }

        if (string.IsNullOrWhiteSpace(options.Value.InternalApiKey) || httpClient.BaseAddress is null)
        {
            return items
                .Select(item => new CatalogPricePreviewResult(item.ProductId, false, item.UnitPrice, 0m))
                .ToArray();
        }

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "v1/engagement/internal/promotions/price-previews");
        request.Content = JsonContent.Create(
            new
            {
                items = items.Select(item => new
                {
                    item.ProductId,
                    unitPriceMinorUnits = (long)Math.Round(item.UnitPrice * 100m, MidpointRounding.AwayFromZero),
                    item.Quantity,
                    item.PiecesPerCarton,
                    item.CategoryIds,
                    item.VendorId
                }),
                customerId,
                customerCategoryIds,
                storeCategoryIds,
                vendorId
            },
            options: Json);

        using HttpResponseMessage response = await httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<IReadOnlyList<CatalogPricePreviewResult>>(
                Error.Failure("Catalog.PricePreviewUnavailable", "Discount price preview is unavailable."));
        }

        PreviewManyBody[]? body = await response.Content.ReadFromJsonAsync<PreviewManyBody[]>(Json, cancellationToken);
        if (body is null)
        {
            return Result.Failure<IReadOnlyList<CatalogPricePreviewResult>>(
                Error.Failure("Catalog.PricePreviewInvalid", "Discount price preview returned an invalid response."));
        }

        return body
            .Select(item => new CatalogPricePreviewResult(
                item.ProductId,
                item.HasDiscount,
                item.FinalPriceMinorUnits / 100m,
                item.DiscountPercent))
            .ToArray();
    }

    private sealed record PreviewManyBody(
        Guid ProductId,
        bool HasDiscount,
        long FinalPriceMinorUnits,
        decimal DiscountPercent);
}
