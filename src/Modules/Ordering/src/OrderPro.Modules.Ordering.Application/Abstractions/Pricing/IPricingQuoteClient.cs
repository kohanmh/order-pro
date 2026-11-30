using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Application.Abstractions.Pricing;

public sealed record ProductOfferLine(Guid ProductId, int Quantity);
public sealed record VerifiedQuoteRequest(Guid VendorProductId, int Quantity);

public sealed record VerifiedQuote(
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
    string Currency,
    DateTime PricedAtUtc,
    DateTime ValidFromUtc,
    DateTime? ValidUntilUtc,
    int? OfferMinimumQuantity,
    IReadOnlyList<Guid>? SupportedPaymentMethodIds,
    IReadOnlyList<Guid>? SupportedDeliveryMethodIds);

public sealed record ResolvedProductOffer(
    Guid ProductId,
    int RequestedQuantity,
    VerifiedQuote? Offer,
    string? SkipReason);

public sealed record VendorBranchMethodRestrictions(
    Guid VendorBranchId,
    IReadOnlyList<Guid>? PaymentMethodIds,
    IReadOnlyList<Guid>? DeliveryMethodIds);

public interface IPricingQuoteClient
{
    async Task<Result<IReadOnlyList<VerifiedQuote>>> ResolveManyAsync(
        Guid customerId,
        Guid storeId,
        IReadOnlyList<VerifiedQuoteRequest> items,
        string bearer,
        CancellationToken cancellationToken)
    {
        var quotes = new List<VerifiedQuote>(items.Count);
        foreach (VerifiedQuoteRequest item in items)
        {
            Result<VerifiedQuote> quote = await ResolveAsync(
                item.VendorProductId, item.Quantity, customerId, storeId, bearer, cancellationToken);
            if (quote.IsFailure)
            {
                return Result.Failure<IReadOnlyList<VerifiedQuote>>(quote.Error);
            }

            quotes.Add(quote.Value);
        }

        return quotes;
    }

    Task<Result<IReadOnlyList<ResolvedProductOffer>>> ResolveProductsAsync(
        Guid customerId,
        Guid storeId,
        IReadOnlyList<ProductOfferLine> lines,
        string bearer,
        CancellationToken cancellationToken);

    Task<Result<VerifiedQuote>> ResolveAsync(
        Guid vendorProductId,
        int quantity,
        Guid customerId,
        Guid? storeId,
        string bearer,
        CancellationToken cancellationToken);

    Task<Result<VendorBranchMethodRestrictions>> GetMethodRestrictionsAsync(
        Guid vendorBranchId,
        string bearer,
        CancellationToken cancellationToken);
}
