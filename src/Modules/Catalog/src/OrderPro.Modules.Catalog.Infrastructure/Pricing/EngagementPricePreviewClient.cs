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

    public async Task<Result<CatalogPricePreview>> PreviewAsync(
        Guid productId,
        decimal unitPrice,
        int quantity,
        int piecesPerCarton,
        IReadOnlyList<Guid> categoryIds,
        Guid? customerId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(options.Value.InternalApiKey) || httpClient.BaseAddress is null)
        {
            return new CatalogPricePreview(false, unitPrice);
        }

        long minor = (long)Math.Round(unitPrice * 100m, MidpointRounding.AwayFromZero);
        using var request = new HttpRequestMessage(HttpMethod.Post, "v1/engagement/internal/promotions/price-preview");
        request.Content = JsonContent.Create(
            new
            {
                productId,
                unitPriceMinorUnits = minor,
                quantity,
                piecesPerCarton,
                categoryIds,
                customerId
            },
            options: Json);
        using HttpResponseMessage response = await httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return new CatalogPricePreview(false, unitPrice);
        }

        PreviewBody? body = await response.Content.ReadFromJsonAsync<PreviewBody>(Json, cancellationToken);
        if (body is null)
        {
            return new CatalogPricePreview(false, unitPrice);
        }

        decimal final = body.FinalPriceMinorUnits / 100m;
        return new CatalogPricePreview(body.HasDiscount, final);
    }

    private sealed record PreviewBody(bool HasDiscount, long FinalPriceMinorUnits);
}
