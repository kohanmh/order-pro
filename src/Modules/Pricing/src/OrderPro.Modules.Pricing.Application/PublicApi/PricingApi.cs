using OrderPro.BuildingBlocks.Application.Composition;
using OrderPro.Modules.Pricing.Application.Abstractions.Identity;
using MediatR;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.LookupVendors;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.ListActiveVendors;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Quotes.Queries.GetVendorListPrices;
using OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveProductOffers;
using OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveVerifiedOfferQuote;
using OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveVerifiedOfferQuotes;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetActiveBranchProducts;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.LookupVendorBranches;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.SearchVendorBranchIds;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetVendorBranchMethodRestrictions;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetActiveBranchProductIds;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.ResolveActiveSupplyPairs;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.MatchBranchCoverage;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.LookupVendorProfiles;
using OrderPro.Modules.Pricing.Application.VendorPrices.Commands.ImportVendorPrices;
using OrderPro.Modules.Pricing.Application.VendorProducts.Commands.ImportVendorProducts;
using OrderPro.Modules.Pricing.Application.VendorProducts.Queries.GetActiveVendorOwners;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.GetVendorProductIds;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.GetActiveVendorOffers;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.GetActiveVendorIds;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.GetVendorDirectory;
using OrderPro.Modules.Pricing.PublicApi;
using OrderPro.Modules.Pricing.Domain;

namespace OrderPro.Modules.Pricing.Application.PublicApi;

[ModulePublicApi(typeof(PricingApi))]
[ModulePublicApi(typeof(IPricingQueryApi), typeof(PricingApi))]
[ModulePublicApi(typeof(IPricingVendorDirectoryApi), typeof(PricingApi))]
[ModulePublicApi(typeof(IPricingAvailabilityApi), typeof(PricingApi))]
[ModulePublicApi(typeof(IPricingOfferApi), typeof(PricingApi))]
[ModulePublicApi(typeof(IPricingCoverageApi), typeof(PricingApi))]
[ModulePublicApi(typeof(IPricingImportApi), typeof(PricingApi))]
internal sealed class PricingApi(ISender sender, ILogger<PricingApi> logger, IPricingCaller? caller = null) : IPricingQueryApi, IPricingImportApi
{
    public async Task<Result<IReadOnlyList<PricingVendorBranchName>>> LookupVendorsAsync(
        IReadOnlyCollection<Guid> vendorIds, CancellationToken cancellationToken = default)
    {
        if (caller?.IsAuthenticated != true)
        {
            return Result.Failure<IReadOnlyList<PricingVendorBranchName>>(Error.Unauthorized("Pricing.Unauthorized", "Authentication required."));
        }

        Result<IReadOnlyList<VendorLookupResponse>> result = await sender.Send(new LookupVendorsQuery(vendorIds), cancellationToken);
        return result.IsSuccess
            ? Result.Success<IReadOnlyList<PricingVendorBranchName>>([.. result.Value.Select(row =>
                new PricingVendorBranchName(row.VendorId, row.VendorName, row.BranchId, row.BranchName))])
            : Result.Failure<IReadOnlyList<PricingVendorBranchName>>(result.Error);
    }

    public async Task<Result<IReadOnlyList<PricingActiveVendor>>> ListActiveVendorsAsync(CancellationToken cancellationToken = default)
    {
        if (caller?.HasPermission("customer-pricing:read") != true)
        {
            return Result.Failure<IReadOnlyList<PricingActiveVendor>>(Error.Forbidden("Pricing.Forbidden", "Pricing access required."));
        }

        Result<IReadOnlyList<ActiveVendorResponse>> result = await sender.Send(new ListActiveVendorsQuery(), cancellationToken);
        return result.IsSuccess
            ? Result.Success<IReadOnlyList<PricingActiveVendor>>([.. result.Value.Select(row =>
                new PricingActiveVendor(row.Id, row.Name, row.ImagePath))])
            : Result.Failure<IReadOnlyList<PricingActiveVendor>>(result.Error);
    }

    public async Task<Result<IReadOnlyList<PricingCoverageMatch>>> MatchCoverageAsync(
        decimal longitude, decimal latitude, CancellationToken cancellationToken = default)
    {
        Result<IReadOnlyList<BranchCoverageMatchResponse>> result =
            await sender.Send(new MatchBranchCoverageQuery(longitude, latitude), cancellationToken);
        return result.IsSuccess
            ? Result.Success<IReadOnlyList<PricingCoverageMatch>>([.. result.Value.Select(row =>
                new PricingCoverageMatch(row.VendorId, row.VendorName, row.CandidateCount, row.BranchId, row.BranchName))])
            : Result.Failure<IReadOnlyList<PricingCoverageMatch>>(result.Error);
    }
    public async Task<IReadOnlyList<VendorLookup>> GetVendorsAsync(CancellationToken cancellationToken = default)
    {
        Result<IReadOnlyList<VendorDirectoryResponse>> result = await sender.Send(
            new GetVendorDirectoryQuery(), cancellationToken);
        if (result.IsFailure)
        {
            throw new InvalidOperationException(result.Error.Code);
        }

        return [.. result.Value.Select(vendor => new VendorLookup(vendor.Id, vendor.Code, vendor.Name, vendor.IsActive))];
    }

    public async Task<IReadOnlyList<Guid>> GetActiveVendorIdsAsync(
        IReadOnlyCollection<Guid> vendorIds,
        CancellationToken cancellationToken = default)
    {
        Result<IReadOnlyList<Guid>> result = await sender.Send(
            new GetActiveVendorIdsQuery(vendorIds), cancellationToken);
        if (result.IsFailure)
        {
            throw new InvalidOperationException(result.Error.Code);
        }

        return result.Value;
    }

    public async Task<IReadOnlyList<PricingProductVendorOwner>> GetActiveVendorOwnersAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default)
    {
        Result<IReadOnlyList<ActiveVendorOwnerResponse>> result = await sender.Send(
            new GetActiveVendorOwnersQuery(productIds), cancellationToken);
        if (result.IsFailure)
        {
            throw new InvalidOperationException(result.Error.Code);
        }

        return [.. result.Value.Select(owner => new PricingProductVendorOwner(owner.ProductId, owner.VendorId))];
    }

    public async Task<Result<IReadOnlyList<PricingResolvedProductOffer>>> ResolveProductOffersAsync(
        Guid customerId,
        Guid storeId,
        IReadOnlyList<PricingProductOfferLine> lines,
        string accessToken,
        Guid userId = default,
        bool isVisitorSession = false,
        CancellationToken cancellationToken = default)
    {
        Result<ResolvedProductOffersResponse> result = await sender.Send(
            new ResolveProductOffersQuery(
                customerId,
                storeId,
                [.. lines.Select(line => new ProductOfferLineRequest(line.ProductId, line.Quantity))],
                UserId: userId,
                IsVisitorSession: isVisitorSession),
            cancellationToken);

        return result.IsFailure
            ? Result.Failure<IReadOnlyList<PricingResolvedProductOffer>>(result.Error)
            : Result.Success<IReadOnlyList<PricingResolvedProductOffer>>(
                [.. result.Value.Items.Select(item => new PricingResolvedProductOffer(
                    item.ProductId,
                    item.RequestedQuantity,
                    item.Offer is null ? null : Map(item.Offer),
                    item.SkipReason))]);
    }

    public async Task<Result<PricingVerifiedOffer>> ResolveVerifiedOfferAsync(
        Guid vendorProductId,
        int quantity,
        Guid customerId,
        Guid? storeId,
        string accessToken,
        Guid userId = default,
        bool isVisitorSession = false,
        CancellationToken cancellationToken = default)
    {
        Result<VerifiedOfferQuoteResponse> result = await sender.Send(
            new ResolveVerifiedOfferQuoteQuery(
                vendorProductId,
                quantity,
                UserId: userId,
                customerId,
                storeId,
                AtUtc: null,
                IsVisitorSession: isVisitorSession,
                IncludeDisplayPrice: false),
            cancellationToken);

        return result.IsFailure
            ? Result.Failure<PricingVerifiedOffer>(result.Error)
            : Result.Success(Map(result.Value));
    }

    public async Task<Result<IReadOnlyList<PricingVerifiedOffer>>> ResolveVerifiedOffersAsync(
        Guid customerId,
        Guid storeId,
        IReadOnlyList<PricingVerifiedOfferRequest> items,
        string accessToken,
        Guid userId = default,
        bool isVisitorSession = false,
        CancellationToken cancellationToken = default)
    {
        if (items.Count == 0)
        {
            return Result.Success<IReadOnlyList<PricingVerifiedOffer>>([]);
        }

        Result<VerifiedOfferQuotesResponse> result = await sender.Send(
            new ResolveVerifiedOfferQuotesQuery(
                [.. items.Select(item => new VerifiedOfferRequest(item.VendorProductId, item.Quantity))],
                UserId: userId,
                customerId,
                storeId,
                AtUtc: null,
                IsVisitorSession: isVisitorSession),
            cancellationToken);

        if (result.IsFailure)
        {
            return Result.Failure<IReadOnlyList<PricingVerifiedOffer>>(result.Error);
        }

        var byPair = new Dictionary<PricingVerifiedOfferRequest, PricingVerifiedOffer>();
        foreach (VerifiedOfferResult item in result.Value.Items)
        {
            var key = new PricingVerifiedOfferRequest(item.Quote.VendorProductId, item.Quantity);
            if (!byPair.TryAdd(key, Map(item.Quote)))
            {
                return Result.Failure<IReadOnlyList<PricingVerifiedOffer>>(PricingErrors.InvalidPricingScope);
            }
        }

        if (byPair.Count != items.Distinct().Count()
            || items.Any(item => !byPair.ContainsKey(item)))
        {
            return Result.Failure<IReadOnlyList<PricingVerifiedOffer>>(PricingErrors.InvalidPricingScope);
        }

        return Result.Success<IReadOnlyList<PricingVerifiedOffer>>(
            [.. items.Select(item => byPair[item])]);
    }

    public async Task<Result<PricingVerifiedOffer>> ResolveSelectedOfferForCartAsync(
        PricingVerifiedOffer selectedOffer,
        int quantity,
        Guid customerId,
        Guid storeId,
        string accessToken,
        Guid userId = default,
        bool isVisitorSession = false,
        CancellationToken cancellationToken = default)
    {
        if (selectedOffer.VendorProductId == Guid.Empty || selectedOffer.VendorBranchId == Guid.Empty)
        {
            return Result.Failure<PricingVerifiedOffer>(PricingErrors.InvalidPricingScope);
        }

        Result<VerifiedOfferQuoteResponse> result = await sender.Send(
            new ResolveVerifiedOfferQuoteQuery(
                selectedOffer.VendorProductId,
                quantity,
                UserId: userId,
                customerId,
                storeId,
                AtUtc: null,
                IsVisitorSession: isVisitorSession,
                ValidatedCartBranchId: selectedOffer.VendorBranchId,
                IncludeDisplayPrice: false),
            cancellationToken);

        return result.IsFailure
            ? Result.Failure<PricingVerifiedOffer>(result.Error)
            : Result.Success(Map(result.Value));
    }

    public async Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveBranchProductsAsync(
        IReadOnlyCollection<Guid> vendorBranchIds,
        CancellationToken cancellationToken = default) =>
        await LoadActiveBranchProductsAsync(vendorBranchIds, productIds: null, cancellationToken);

    public async Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveBranchProductsAsync(
        IReadOnlyCollection<Guid> vendorBranchIds,
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default) =>
        await LoadActiveBranchProductsAsync(vendorBranchIds, productIds, cancellationToken);

    public async Task<PricingActiveBranchProduct?> GetActiveBranchProductAsync(
        Guid vendorProductId,
        IReadOnlyCollection<Guid> vendorBranchIds,
        CancellationToken cancellationToken = default)
    {
        if (vendorProductId == Guid.Empty)
        {
            return null;
        }

        IReadOnlyList<PricingActiveBranchProduct> products = await LoadActiveBranchProductsAsync(
            vendorBranchIds, productIds: null, cancellationToken, vendorProductId);
        return products.SingleOrDefault();
    }

    private async Task<IReadOnlyList<PricingActiveBranchProduct>> LoadActiveBranchProductsAsync(
        IReadOnlyCollection<Guid> vendorBranchIds,
        IReadOnlyCollection<Guid>? productIds,
        CancellationToken cancellationToken,
        Guid? vendorProductId = null)
    {
        if (vendorBranchIds is null || vendorBranchIds.Count == 0)
        {
            return [];
        }

        Result<IReadOnlyList<ActiveBranchProductResponse>> result = await sender.Send(
            new GetActiveBranchProductsQuery(
                [.. vendorBranchIds],
                productIds is null ? null : [.. productIds],
                vendorProductId),
            cancellationToken);
        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "PricingApi GetActiveBranchProductsAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return [];
        }

        return
        [
            .. result.Value.Select(item => new PricingActiveBranchProduct(
                item.VendorId,
                item.VendorBranchId,
                item.ProductId,
                item.VendorProductId,
                item.MinimumQuantity))
        ];
    }

    public async Task<Result<IReadOnlyList<PricingSupplyOffer>>> ResolveActiveSupplyPairsAsync(
        IReadOnlyList<PricingSupplyPair> pairs,
        CancellationToken cancellationToken = default)
    {
        PricingSupplyPair[] requested =
        [
            .. (pairs ?? [])
                .Where(pair => pair.ProductId != Guid.Empty
                    && pair.VendorBranchId != Guid.Empty
                    && pair.VendorId != Guid.Empty)
                .Distinct()
        ];
        if (requested.Length == 0)
        {
            return Result.Success<IReadOnlyList<PricingSupplyOffer>>([]);
        }

        List<PricingSupplyOffer> offers = new(requested.Length);
        foreach (PricingSupplyPair[] batch in requested.Chunk(500))
        {
            Result<IReadOnlyList<ActiveSupplyPairResponse>> result = await sender.Send(
                new ResolveActiveSupplyPairsQuery(
                [
                    .. batch.Select(pair => new SupplyPairRequest(pair.ProductId, pair.VendorBranchId, pair.VendorId))
                ]),
                cancellationToken);
            if (result.IsFailure)
            {
                return Result.Failure<IReadOnlyList<PricingSupplyOffer>>(result.Error);
            }

            offers.AddRange(result.Value.Select(offer => new PricingSupplyOffer(
                offer.ProductId,
                offer.VendorId,
                offer.VendorBranchId,
                offer.VendorProductId,
                offer.MinimumQuantity,
                offer.Status)));
        }

        return offers;
    }

    public async Task<IReadOnlyList<Guid>> GetActiveProductIdsForBranchesAsync(
        IReadOnlyCollection<Guid> vendorBranchIds,
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default)
    {
        if (productIds is null || productIds.Count == 0)
        {
            return [];
        }

        IReadOnlyList<PricingActiveBranchProduct> products =
            await LoadActiveBranchProductsAsync(vendorBranchIds, productIds, cancellationToken);
        return [.. products.Select(item => item.ProductId).Distinct()];
    }

    public async Task<IReadOnlyList<Guid>> GetActiveProductIdsForBranchesAsync(
        IReadOnlyCollection<Guid> vendorBranchIds,
        Guid? vendorId,
        IReadOnlyCollection<Guid>? productIds,
        CancellationToken cancellationToken = default)
    {
        if (vendorBranchIds.Count == 0 || productIds is { Count: 0 })
        {
            return [];
        }

        IEnumerable<Guid[]?> batches = productIds is null
            ? [null]
            : productIds.Where(id => id != Guid.Empty).Distinct().Chunk(500)
                .Select(batch => (Guid[]?)batch);
        var ids = new HashSet<Guid>();
        foreach (Guid[]? batch in batches)
        {
            Result<IReadOnlyList<Guid>> result = await sender.Send(
                new GetActiveBranchProductIdsQuery(vendorBranchIds, vendorId, batch),
                cancellationToken);
            if (result.IsFailure)
            {
                throw new InvalidOperationException(result.Error.Code);
            }

            ids.UnionWith(result.Value);
        }

        return [.. ids];
    }

    public async Task<IReadOnlyList<Guid>> GetActiveProductIdsForVendorAsync(
        Guid vendorId,
        CancellationToken cancellationToken = default)
    {
        if (vendorId == Guid.Empty)
        {
            return [];
        }

        Result<IReadOnlyList<Guid>> result = await sender.Send(
            new GetVendorProductIdsQuery(vendorId),
            cancellationToken);
        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "PricingApi GetActiveProductIdsForVendorAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return [];
        }

        return [.. result.Value.Where(id => id != Guid.Empty).Distinct()];
    }

    public async Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveVendorOffersAsync(
        Guid vendorId,
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default)
    {
        Guid[] ids = [.. productIds.Where(id => id != Guid.Empty).Distinct()];
        if (vendorId == Guid.Empty || ids.Length == 0)
        {
            return [];
        }

        var offers = new List<PricingActiveBranchProduct>();
        foreach (Guid[] batch in ids.Chunk(500))
        {
            Result<IReadOnlyList<ActiveBranchProductResponse>> result = await sender.Send(
                new GetActiveVendorOffersQuery(vendorId, batch), cancellationToken);
            if (result.IsFailure)
            {
                throw new InvalidOperationException(result.Error.Code);
            }

            offers.AddRange(result.Value.Select(item => new PricingActiveBranchProduct(
                item.VendorId, item.VendorBranchId, item.ProductId,
                item.VendorProductId, item.MinimumQuantity)));
        }

        return offers;
    }

    public async Task<PricingBranchProductIdsLookup> GetActiveProductIdsForBranchAsync(
        Guid vendorBranchId,
        CancellationToken cancellationToken = default)
    {
        if (vendorBranchId == Guid.Empty)
        {
            return new PricingBranchProductIdsLookup(true, []);
        }

        Result<IReadOnlyList<ActiveBranchProductResponse>> result = await sender.Send(
            new GetActiveBranchProductsQuery([vendorBranchId], ProductIds: null),
            cancellationToken);
        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "PricingApi GetActiveProductIdsForBranchAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return new PricingBranchProductIdsLookup(false, []);
        }

        return new PricingBranchProductIdsLookup(
            true,
            [.. result.Value.Select(item => item.ProductId).Where(id => id != Guid.Empty).Distinct()]);
    }

    public async Task<IReadOnlyList<PricingVendorListPrice>> GetVendorListPricesAsync(
        IReadOnlyList<PricingVendorListPriceItem> items,
        Guid? vendorId = null,
        Guid? customerId = null,
        Guid? storeId = null,
        Guid userId = default,
        bool isVisitorSession = false,
        CancellationToken cancellationToken = default) =>
        await GetVendorListPricesCoreAsync(
            items,
            vendorId,
            customerId,
            storeId,
            allowedVendorBranchIds: null,
            userId,
            isVisitorSession,
            cancellationToken);

    public async Task<IReadOnlyList<PricingVendorListPrice>> GetVendorListPricesAsync(
        IReadOnlyList<PricingVendorListPriceItem> items,
        Guid? vendorId,
        Guid? customerId,
        Guid? storeId,
        IReadOnlyCollection<Guid> allowedVendorBranchIds,
        Guid userId = default,
        bool isVisitorSession = false,
        CancellationToken cancellationToken = default) =>
        await GetVendorListPricesCoreAsync(
            items,
            vendorId,
            customerId,
            storeId,
            allowedVendorBranchIds,
            userId,
            isVisitorSession,
            cancellationToken);

    public async Task<IReadOnlyList<PricingVendorListPrice>> GetSelectedVendorListPricesAsync(
        IReadOnlyList<PricingSelectedVendorOffer> offers,
        Guid customerId,
        Guid storeId,
        Guid userId = default,
        bool isVisitorSession = false,
        CancellationToken cancellationToken = default)
    {
        if (offers.Count == 0 || customerId == Guid.Empty || storeId == Guid.Empty)
        {
            return [];
        }

        Result<IReadOnlyList<VendorListPriceResponse>> result = await sender.Send(
            new GetVendorListPricesQuery(
                [.. offers.GroupBy(offer => offer.ProductId)
                    .Select(group => new VendorListPriceItem(group.Key, group.First().Quantity))],
                VendorId: null,
                CustomerId: customerId,
                StoreId: storeId,
                IsVisitorSession: isVisitorSession,
                UserId: userId,
                SelectedOffers: [.. offers.Select(offer => new SelectedVendorListPriceOffer(
                    offer.ProductId, offer.VendorId, offer.VendorBranchId,
                    offer.VendorProductId, offer.Quantity, offer.MinimumQuantity))]),
            cancellationToken);
        if (result.IsFailure)
        {
            logger.LogError("PricingApi GetSelectedVendorListPricesAsync failed: {ErrorCode}", result.Error.Code);
            return [];
        }

        return [.. result.Value.Select(item => new PricingVendorListPrice(
            item.ProductId, item.Price, item.VendorId, item.VendorBranchId,
            item.VendorProductId, item.PriceId, item.ValidFromUtc, item.ValidUntilUtc))];
    }

    private async Task<IReadOnlyList<PricingVendorListPrice>> GetVendorListPricesCoreAsync(
        IReadOnlyList<PricingVendorListPriceItem> items,
        Guid? vendorId,
        Guid? customerId,
        Guid? storeId,
        IReadOnlyCollection<Guid>? allowedVendorBranchIds,
        Guid userId = default,
        bool isVisitorSession = false,
        CancellationToken cancellationToken = default)
    {
        if (items is null || items.Count == 0)
        {
            return [];
        }

        HashSet<Guid>? branchScope = allowedVendorBranchIds is null
            ? null
            : [.. allowedVendorBranchIds.Where(id => id != Guid.Empty)];
        if (branchScope is { Count: 0 })
        {
            return [];
        }

        Result<IReadOnlyList<VendorListPriceResponse>> result = await sender.Send(
            new GetVendorListPricesQuery(
                [.. items.Select(item => new VendorListPriceItem(item.ProductId, item.Quantity))],
                vendorId,
                customerId,
                storeId,
                IsVisitorSession: isVisitorSession,
                AllowedVendorBranchIds: branchScope,
                UserId: userId),
            cancellationToken);

        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "PricingApi GetVendorListPricesAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return [];
        }

        return
        [
            .. result.Value.Select(item => new PricingVendorListPrice(
                item.ProductId,
                item.Price,
                item.VendorId,
                item.VendorBranchId,
                item.VendorProductId,
                item.PriceId,
                item.ValidFromUtc,
                item.ValidUntilUtc))
        ];
    }

    public async Task<ImportPricingVendorProductsResponse> ImportVendorProductsAsync(
        ImportPricingVendorProductsRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Items.Count == 0)
        {
            return new ImportPricingVendorProductsResponse([]);
        }

        var command = new ImportVendorProductsCommand(
            [.. request.Items.Select(item => new ImportVendorProductItem(
                Id: item.Id,
                Action: item.Action,
                IdempotencyKey: item.IdempotencyKey,
                VendorBranchId: item.VendorBranchId,
                ProductId: item.ProductId,
                VendorSku: item.VendorSku,
                MinimumQuantity: item.MinimumQuantity,
                IsActive: item.IsActive))]);

        Result<ImportVendorProductsResult> result = await sender.Send(command, cancellationToken);

        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "PricingApi ImportVendorProductsAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return new ImportPricingVendorProductsResponse(
                [.. request.Items.Select(item => new ImportPricingVendorProductItemResult(
                    item.Id,
                    false,
                    result.Error.Code))]);
        }

        return new ImportPricingVendorProductsResponse(
            [.. result.Value.Results.Select(item => new ImportPricingVendorProductItemResult(
                item.Id,
                item.Succeeded,
                item.ErrorCode))]);
    }

    private static PricingVerifiedOffer Map(VerifiedOfferQuoteResponse quote) =>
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

    public async Task<ImportPricingVendorPricesResponse> ImportVendorPricesAsync(
        ImportPricingVendorPricesRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Items.Count == 0)
        {
            return new ImportPricingVendorPricesResponse([]);
        }

        var command = new ImportVendorPricesCommand(
            [.. request.Items.Select(item => new ImportVendorPriceItem(
                Id: item.Id,
                Action: item.Action,
                IdempotencyKey: item.IdempotencyKey,
                VendorProductId: item.VendorProductId,
                CustomerId: item.CustomerId,
                StoreId: item.StoreId,
                MinimumQuantity: item.MinimumQuantity,
                Price: item.Price,
                UnitCost: item.UnitCost,
                ValidFromUtc: item.ValidFromUtc,
                ValidUntilUtc: item.ValidUntilUtc,
                IsActive: item.IsActive,
                CreatedByUserId: item.CreatedByUserId))]);

        Result<ImportVendorPricesResult> result = await sender.Send(command, cancellationToken);

        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "PricingApi ImportVendorPricesAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return new ImportPricingVendorPricesResponse(
                [.. request.Items.Select(item => new ImportPricingVendorPriceItemResult(
                    item.Id,
                    false,
                    result.Error.Code))]);
        }

        return new ImportPricingVendorPricesResponse(
            [.. result.Value.Results.Select(item => new ImportPricingVendorPriceItemResult(
                item.Id,
                item.Succeeded,
                item.ErrorCode))]);
    }

    public async Task<IReadOnlyList<PricingVendorBranchLookup>> LookupVendorBranchesAsync(
        IReadOnlyCollection<Guid> vendorBranchIds,
        CancellationToken cancellationToken = default)
    {
        if (vendorBranchIds is null || vendorBranchIds.Count == 0)
        {
            return [];
        }

        Result<IReadOnlyList<VendorBranchLookupResponse>> result = await sender.Send(
            new LookupVendorBranchesQuery(vendorBranchIds),
            cancellationToken);
        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "PricingApi LookupVendorBranchesAsync failed: {ErrorCode}",
                    result.Error.Code);
            }

            return [];
        }

        return
        [
            .. result.Value.Select(item => new PricingVendorBranchLookup(
                item.Id,
                item.Name ?? string.Empty,
                item.Code ?? string.Empty,
                item.VendorId,
                item.VendorName ?? string.Empty,
                item.IsActive))
        ];
    }

    public async Task<IReadOnlyList<Guid>> SearchVendorBranchIdsAsync(
        string searchTerm,
        CancellationToken cancellationToken = default)
    {
        Result<IReadOnlyList<Guid>> result = await sender.Send(
            new SearchVendorBranchIdsQuery(searchTerm),
            cancellationToken);
        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "PricingApi SearchVendorBranchIdsAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return [];
        }

        return result.Value;
    }

    public async Task<Result<IReadOnlyList<PricingVendorProfile>>> LookupVendorProfilesAsync(
        IReadOnlyCollection<Guid> vendorIds,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (vendorIds is null || vendorIds.Count == 0)
        {
            return Result.Success<IReadOnlyList<PricingVendorProfile>>([]);
        }

        Result<IReadOnlyList<VendorProfileResponse>> result = await sender.Send(
            new LookupVendorProfilesQuery(vendorIds),
            cancellationToken);

        return result.IsSuccess
            ? Result.Success<IReadOnlyList<PricingVendorProfile>>(
                [.. result.Value.Select(item => new PricingVendorProfile(item.Id, item.Name, item.ImagePath))])
            : Result.Failure<IReadOnlyList<PricingVendorProfile>>(result.Error);
    }

    public async Task<Result<PricingVendorBranchMethodRestrictions>> GetVendorBranchMethodRestrictionsAsync(
        Guid vendorBranchId,
        CancellationToken cancellationToken = default)
    {
        Result<VendorBranchMethodRestrictionsResponse> result = await sender.Send(
            new GetVendorBranchMethodRestrictionsQuery(vendorBranchId),
            cancellationToken);
        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "PricingApi GetVendorBranchMethodRestrictionsAsync failed: {ErrorCode}",
                    result.Error.Code);
            }

            return Result.Failure<PricingVendorBranchMethodRestrictions>(result.Error);
        }

        return new PricingVendorBranchMethodRestrictions(
            result.Value.VendorBranchId,
            result.Value.PaymentMethodIds,
            result.Value.DeliveryMethodIds);
    }
}
