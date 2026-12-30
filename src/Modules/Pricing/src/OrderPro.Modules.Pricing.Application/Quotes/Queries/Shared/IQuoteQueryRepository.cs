using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Customers.PublicApi;
using ListOfferRow = OrderPro.Modules.Pricing.Application.Quotes.Queries.GetVendorListPrices.GetVendorListPricesQueryHandler.OfferRow;
using ScopedOfferRow = OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveProductOffers.ResolveProductOffersQueryHandler.OfferRow;
using ScopedRestrictionRow = OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveProductOffers.ResolveProductOffersQueryHandler.RestrictionRow;
using OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveProductOffers;
using VerifiedOfferRow = OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveVerifiedOfferQuote.ResolveVerifiedOfferQuoteQueryHandler.OfferRow;
using VerifiedRestrictionRow = OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveVerifiedOfferQuote.ResolveVerifiedOfferQuoteQueryHandler.RestrictionRow;
using VerifiedOffersRow = OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveVerifiedOfferQuotes.ResolveVerifiedOfferQuotesQueryHandler.OfferRow;
using VerifiedRestrictionsRow = OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveVerifiedOfferQuotes.ResolveVerifiedOfferQuotesQueryHandler.RestrictionRow;
using OrderPro.Modules.Pricing.Application.Quotes.Queries.Shared;
namespace OrderPro.Modules.Pricing.Application.Quotes.Queries.Shared;

internal interface IQuoteQueryRepository : IQueryRepository
{
    Task<EffectivePriceRow?> ResolveAsync(Guid vendorProductId, int quantity, Guid? customerId, Guid? storeId, DateTime atUtc, CancellationToken cancellationToken);
    Task<IReadOnlyList<EffectivePriceMatch>> ResolveManyAsync(IReadOnlyCollection<EffectivePriceRequest> requests, Guid? customerId, Guid? storeId, DateTime atUtc, CancellationToken cancellationToken);
    Task<IReadOnlyList<ListOfferRow>> GetListOffersAsync(Guid[] productIds, Guid? vendorId, Guid? visitorVendorBranchId, bool hasAllowedBranches, Guid[] allowedVendorBranchIds, CancellationToken cancellationToken);
    Task<Dictionary<Guid, Guid>> LoadProductIdsAsync(Guid[] vendorProductIds, CancellationToken cancellationToken);
    Task<List<ScopedOfferRow>> GetScopedOffersAsync(ResolveProductOffersQueryHandler.OfferScopePair[] pairs, CancellationToken cancellationToken);
    Task<List<ScopedRestrictionRow>> GetScopedRestrictionsAsync(Guid[] ids, CancellationToken cancellationToken);
    Task<IReadOnlyList<CustomerOrderableBranch>> LoadOrderableBranchesAsync(Guid[] branchIds, CancellationToken cancellationToken);
    Task<VerifiedOfferRow?> GetVerifiedOfferAsync(Guid vendorProductId, CancellationToken cancellationToken);
    Task<List<VerifiedRestrictionRow>> GetVerifiedRestrictionsAsync(Guid vendorBranchId, CancellationToken cancellationToken);
    Task<Dictionary<Guid, VerifiedOffersRow>> GetVerifiedOffersAsync(Guid[] offerIds, CancellationToken cancellationToken);
    Task<List<VerifiedRestrictionsRow>> GetVerifiedRestrictionsManyAsync(Guid[] branchIds, CancellationToken cancellationToken);
}