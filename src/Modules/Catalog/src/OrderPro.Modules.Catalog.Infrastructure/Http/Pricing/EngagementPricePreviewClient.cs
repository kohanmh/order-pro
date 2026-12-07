using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Pricing;

namespace OrderPro.Modules.Catalog.Infrastructure.Http.Pricing;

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
        // Catalog list prices are IRR Rial amounts (same as Ordering cart unit prices).
        // Engagement treats unitPriceMinorUnits / MaximumDiscountAmount in that same
        // scale — do not ×100 here or سقف تخفیف (Rial) binds against an inflated line.
        // Exclusive net may be 2dp (TaxPolicy.NetFromGross); casting to long is only for
        // the discount engine. ProductCardPricing recomputes finalPrice via 2dp percent
        // math so this round-trip cannot invent +0.06 on tax-inclusive list prices.
        request.Content = JsonContent.Create(
            new
            {
                items = items.Select(item => new
                {
                    item.ProductId,
                    unitPriceMinorUnits = (long)Math.Round(item.UnitPrice, MidpointRounding.AwayFromZero),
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

        try
        {
            using HttpResponseMessage response = await httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<IReadOnlyList<CatalogPricePreviewResult>>(
                    Error.Problem("Catalog.PricePreviewUnavailable", "Discount price preview is unavailable."));
            }

            PreviewManyBody[]? body =
                await response.Content.ReadFromJsonAsync<PreviewManyBody[]>(Json, cancellationToken);
            if (body is null)
            {
                return Result.Failure<IReadOnlyList<CatalogPricePreviewResult>>(
                    Error.Problem("Catalog.PricePreviewInvalid", "Discount price preview returned an invalid response."));
            }

            return body
                .Select(item => new CatalogPricePreviewResult(
                    item.ProductId,
                    item.HasDiscount,
                    item.FinalPriceMinorUnits,
                    item.DiscountPercent,
                    item.MaxMarginPercent > 0 ? item.MaxMarginPercent : item.DiscountPercent,
                    item.HasTimedDiscount))
                .ToArray();
        }
        catch (HttpRequestException)
        {
            return Result.Failure<IReadOnlyList<CatalogPricePreviewResult>>(
                Error.Problem("Catalog.PricePreviewUnavailable", "Discount price preview is unavailable."));
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<IReadOnlyList<CatalogPricePreviewResult>>(
                Error.Problem("Catalog.PricePreviewUnavailable", "Discount price preview is unavailable."));
        }
        catch (JsonException)
        {
            return Result.Failure<IReadOnlyList<CatalogPricePreviewResult>>(
                Error.Problem("Catalog.PricePreviewInvalid", "Discount price preview returned an invalid response."));
        }
    }

    private sealed record PreviewManyBody(
        Guid ProductId,
        bool HasDiscount,
        long FinalPriceMinorUnits,
        decimal DiscountPercent,
        decimal MaxMarginPercent = 0,
        bool HasTimedDiscount = false);
}
