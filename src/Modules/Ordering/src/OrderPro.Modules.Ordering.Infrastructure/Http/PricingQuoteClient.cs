using OrderPro.Modules.Ordering.Domain;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;

namespace OrderPro.Modules.Ordering.Infrastructure.Http;

internal sealed class PricingQuoteClient(HttpClient http) : IPricingQuoteClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Result<IReadOnlyList<VerifiedQuote>>> ResolveManyAsync(
        Guid customerId,
        Guid storeId,
        IReadOnlyList<VerifiedQuoteRequest> items,
        string bearer,
        CancellationToken cancellationToken)
    {
        if (items.Count == 0)
        {
            return Array.Empty<VerifiedQuote>();
        }

        try
        {
            using HttpRequestMessage request = Authorized(HttpMethod.Post, "v1/pricing/verified-offer-quotes", bearer);
            request.Content = JsonContent.Create(new
            {
                CustomerId = customerId,
                StoreId = storeId,
                Items = items
            }, options: Json);
            using HttpResponseMessage response = await http.SendAsync(
                request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            VerifiedQuotesEnvelope? envelope = await ReadAsync<VerifiedQuotesEnvelope>(response, cancellationToken);
            if (!response.IsSuccessStatusCode || envelope?.Items is null)
            {
                return Result.Failure<IReadOnlyList<VerifiedQuote>>(OrderingErrors.PricingQuoteFailed);
            }

            var byPair = new Dictionary<VerifiedQuoteRequest, VerifiedQuote>();
            foreach (VerifiedQuoteItemEnvelope item in envelope.Items)
            {
                var key = new VerifiedQuoteRequest(item.Quote.VendorProductId, item.Quantity);
                if (!byPair.TryAdd(key, Map(item.Quote)))
                {
                    return Result.Failure<IReadOnlyList<VerifiedQuote>>(OrderingErrors.PricingQuoteFailed);
                }
            }

            if (byPair.Count != items.Distinct().Count()
                || items.Any(item => !byPair.ContainsKey(item)))
            {
                return Result.Failure<IReadOnlyList<VerifiedQuote>>(OrderingErrors.PricingQuoteFailed);
            }

            return items.Select(item => byPair[item]).ToArray();
        }
        catch (HttpRequestException)
        {
            return Result.Failure<IReadOnlyList<VerifiedQuote>>(OrderingErrors.PricingQuoteFailed);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<IReadOnlyList<VerifiedQuote>>(OrderingErrors.PricingQuoteFailed);
        }
    }

    public async Task<Result<IReadOnlyList<ResolvedProductOffer>>> ResolveProductsAsync(
        Guid customerId,
        Guid storeId,
        IReadOnlyList<ProductOfferLine> lines,
        string bearer,
        CancellationToken cancellationToken)
    {
        try
        {
            using HttpRequestMessage request = Authorized(HttpMethod.Post, "v1/pricing/product-offers/resolve", bearer);
            request.Content = JsonContent.Create(new
            {
                CustomerId = customerId,
                StoreId = storeId,
                Lines = lines
            }, options: Json);

            using HttpResponseMessage response = await http.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);

            ProductOffersEnvelope? envelope = await ReadAsync<ProductOffersEnvelope>(response, cancellationToken);
            if (!response.IsSuccessStatusCode || envelope?.Items is null)
            {
                return Result.Failure<IReadOnlyList<ResolvedProductOffer>>(OrderingErrors.ProductOfferResolutionFailed);
            }

            return envelope.Items.Select(Map).ToArray();
        }
        catch (HttpRequestException)
        {
            return Result.Failure<IReadOnlyList<ResolvedProductOffer>>(OrderingErrors.ProductOfferResolutionFailed);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<IReadOnlyList<ResolvedProductOffer>>(OrderingErrors.ProductOfferResolutionFailed);
        }
    }

    public async Task<Result<VerifiedQuote>> ResolveAsync(
        Guid vendorProductId,
        int quantity,
        Guid customerId,
        Guid? storeId,
        string bearer,
        CancellationToken cancellationToken)
    {
        try
        {
            using HttpRequestMessage request = Authorized(HttpMethod.Post, "v1/pricing/verified-offer-quote", bearer);
            request.Content = JsonContent.Create(new
            {
                VendorProductId = vendorProductId,
                Quantity = quantity,
                CustomerId = customerId,
                StoreId = storeId,
                AtUtc = (DateTime?)null
            }, options: Json);

            using HttpResponseMessage response = await http.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);

            QuoteEnvelope? envelope = await ReadAsync<QuoteEnvelope>(response, cancellationToken);
            if (!response.IsSuccessStatusCode || envelope is null)
            {
                return Result.Failure<VerifiedQuote>(OrderingErrors.PricingQuoteFailed);
            }

            return Map(envelope);
        }
        catch (HttpRequestException)
        {
            return Result.Failure<VerifiedQuote>(OrderingErrors.PricingQuoteFailed);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<VerifiedQuote>(OrderingErrors.PricingQuoteFailed);
        }
    }

    public async Task<Result<VendorBranchMethodRestrictions>> GetMethodRestrictionsAsync(
        Guid vendorBranchId,
        string bearer,
        CancellationToken cancellationToken)
    {
        try
        {
            using HttpRequestMessage request = Authorized(
                HttpMethod.Get,
                $"v1/pricing/vendor-branches/{vendorBranchId:D}/method-restrictions",
                bearer);

            using HttpResponseMessage response = await http.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);

            RestrictionsEnvelope? envelope = await ReadAsync<RestrictionsEnvelope>(response, cancellationToken);
            if (!response.IsSuccessStatusCode || envelope is null)
            {
                return Result.Failure<VendorBranchMethodRestrictions>(OrderingErrors.PricingQuoteFailed);
            }

            return new VendorBranchMethodRestrictions(
                envelope.VendorBranchId,
                envelope.PaymentMethodIds,
                envelope.DeliveryMethodIds);
        }
        catch (HttpRequestException)
        {
            return Result.Failure<VendorBranchMethodRestrictions>(OrderingErrors.PricingQuoteFailed);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<VendorBranchMethodRestrictions>(OrderingErrors.PricingQuoteFailed);
        }
    }

    private static HttpRequestMessage Authorized(HttpMethod method, string path, string bearer)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        return request;
    }

    private static async Task<T?> ReadAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        string raw = await response.Content.ReadAsStringAsync(cancellationToken);
        try
        {
            return JsonSerializer.Deserialize<T>(raw, Json);
        }
        catch (JsonException)
        {
            return default;
        }
    }

    private static ResolvedProductOffer Map(ResolvedOfferEnvelope item) =>
        new(item.ProductId, item.RequestedQuantity, item.Offer is null ? null : Map(item.Offer), item.SkipReason);

    private static VerifiedQuote Map(QuoteEnvelope quote) =>
        new(
            quote.VendorProductId,
            quote.ProductId,
            quote.VendorId,
            quote.VendorBranchId,
            quote.PriceId,
            quote.SellPrice,
            quote.UnitCost,
            quote.PricingSource,
            quote.PricingReference,
            quote.VendorName,
            quote.Currency,
            quote.PricedAtUtc,
            quote.ValidFromUtc,
            quote.ValidUntilUtc,
            quote.OfferMinimumQuantity,
            quote.SupportedPaymentMethodIds,
            quote.SupportedDeliveryMethodIds);

    private sealed record ProductOffersEnvelope(IReadOnlyList<ResolvedOfferEnvelope> Items);

    private sealed record VerifiedQuotesEnvelope(IReadOnlyList<VerifiedQuoteItemEnvelope> Items);

    private sealed record VerifiedQuoteItemEnvelope(int Quantity, QuoteEnvelope Quote);

    private sealed record ResolvedOfferEnvelope(
        Guid ProductId,
        int RequestedQuantity,
        QuoteEnvelope? Offer,
        string? SkipReason);

    private sealed record QuoteEnvelope(
        Guid VendorProductId,
        Guid ProductId,
        Guid VendorId,
        Guid VendorBranchId,
        Guid PriceId,
        decimal SellPrice,
        decimal UnitCost,
        string PricingSource,
        string PricingReference,
        string VendorName,
        string? VendorBranchName,
        string Currency,
        DateTime PricedAtUtc,
        DateTime ValidFromUtc,
        DateTime? ValidUntilUtc,
        int? OfferMinimumQuantity,
        IReadOnlyList<Guid>? SupportedPaymentMethodIds,
        IReadOnlyList<Guid>? SupportedDeliveryMethodIds);

    private sealed record RestrictionsEnvelope(
        Guid VendorBranchId,
        IReadOnlyList<Guid>? PaymentMethodIds,
        IReadOnlyList<Guid>? DeliveryMethodIds);
}
