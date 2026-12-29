using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.FieldSales.PublicApi;
using OrderPro.Modules.Pricing.Application.Abstractions.FieldSales;
using OrderPro.Modules.Pricing.Application.Quotes.Queries.Shared;
using OrderPro.Modules.Pricing.Domain;
using OrderPro.Modules.Pricing.Domain.VendorBranches;
using OrderPro.Modules.Pricing.Domain.VendorProducts;

namespace OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveVerifiedOfferQuote;

internal sealed class ResolveVerifiedOfferQuoteQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerApi customerApi,
    ICatalogApi catalogApi,
    IFieldSalesApi fieldSalesApi,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<ResolveVerifiedOfferQuoteQuery, VerifiedOfferQuoteResponse>
{
    public async Task<Result<VerifiedOfferQuoteResponse>> Handle(
        ResolveVerifiedOfferQuoteQuery request,
        CancellationToken cancellationToken)
    {
        Result<(Guid? VisitorVendorBranchId, IReadOnlySet<Guid>? VisitorProductIds)> visitor =
            await VisitorPricingScope.ResolveFiltersAsync(
                request.IsVisitorSession,
                request.UserId,
                fieldSalesApi,
                cancellationToken);
        if (visitor.IsFailure)
        {
            return Result.Failure<VerifiedOfferQuoteResponse>(visitor.Error);
        }

        (Guid? visitorVendorBranchId, IReadOnlySet<Guid>? visitorProductIds) = visitor.Value;

        HashSet<Guid>? assignedBranches = null;
        Dictionary<Guid, Guid>? vendorByBranch = null;
        if (request.StoreId is Guid storeId && storeId != Guid.Empty)
        {
            if (request.CustomerId is not Guid customerId || customerId == Guid.Empty)
            {
                return Result.Failure<VerifiedOfferQuoteResponse>(PricingErrors.InvalidPricingScope);
            }

            Result<IReadOnlyList<CustomerOrderableBranch>> currentBranches =
                await ResolveCurrentBranchesAsync(request, customerId, storeId, cancellationToken);
            if (currentBranches.IsFailure)
            {
                return Result.Failure<VerifiedOfferQuoteResponse>(currentBranches.Error);
            }

            if (currentBranches.Value.Any(branch => branch.VendorBranchId == Guid.Empty || branch.VendorId == Guid.Empty))
            {
                return Result.Failure<VerifiedOfferQuoteResponse>(PricingErrors.OrderableBranchVendorMappingMissing);
            }

            if (currentBranches.Value
                .GroupBy(branch => branch.VendorId)
                .Any(group => group.Select(branch => branch.VendorBranchId).Distinct().Skip(1).Any()))
            {
                return Result.Failure<VerifiedOfferQuoteResponse>(PricingErrors.OrderableBranchAmbiguous);
            }

            vendorByBranch = currentBranches.Value
                .GroupBy(branch => branch.VendorBranchId)
                .ToDictionary(group => group.Key, group => group.Single().VendorId);
            assignedBranches = [.. vendorByBranch.Keys];

            if (request.ValidatedCartBranchId is Guid validatedCartBranchId
                && (validatedCartBranchId == Guid.Empty || !assignedBranches.Contains(validatedCartBranchId)))
            {
                return Result.Failure<VerifiedOfferQuoteResponse>(PricingErrors.CustomerStoreAccessDenied);
            }
        }
        else if (request.ValidatedCartBranchId is not null)
        {
            return Result.Failure<VerifiedOfferQuoteResponse>(PricingErrors.InvalidPricingScope);
        }
        else
        {
            Result scope = await customerApi.EnsurePricingScopeAsync(
                request.CustomerId,
                request.StoreId,
                request.UserId,
                cancellationToken);

            if (scope.IsFailure)
            {
                return Result.Failure<VerifiedOfferQuoteResponse>(
                    MapCustomerError(scope.Error, PricingErrors.InvalidPricingScope));
            }
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string offerSql =
            $"""
            SELECT
                vp.[Id] AS {nameof(OfferRow.Id)},
                vp.[ProductId] AS {nameof(OfferRow.ProductId)},
                vp.[VendorBranchId] AS {nameof(OfferRow.VendorBranchId)},
                NULLIF(vp.[MinimumQuantity], 0) AS {nameof(OfferRow.MinimumQuantity)},
                vb.[VendorId] AS {nameof(OfferRow.VendorId)},
                vb.[Name] AS {nameof(OfferRow.VendorBranchName)},
                v.[Name] AS {nameof(OfferRow.VendorName)}
            FROM [pricing].VendorProducts AS vp
            INNER JOIN [pricing].VendorBranches AS vb ON vb.[Id] = vp.[VendorBranchId]
            INNER JOIN [pricing].Vendors AS v ON v.[Id] = vb.[VendorId]
            WHERE vp.[Id] = @VendorProductId
              AND vp.[IsActive] = 1
              AND vb.[IsActive] = 1
              AND v.[IsActive] = 1;
            """;

        OfferRow? offer = await connection.QuerySingleOrDefaultAsync<OfferRow>(
            new CommandDefinition(offerSql, new { request.VendorProductId }, cancellationToken: cancellationToken));

        if (offer is null)
        {
            return Result.Failure<VerifiedOfferQuoteResponse>(VendorProductErrors.NotFound(request.VendorProductId));
        }

        Result<IReadOnlyList<CatalogProductLookupItem>> ownerLookupResult =
            await catalogApi.LookupProductsResultAsync([offer.ProductId], cancellationToken);
        if (ownerLookupResult.IsFailure)
        {
            return Result.Failure<VerifiedOfferQuoteResponse>(ownerLookupResult.Error);
        }

        IReadOnlyList<CatalogProductLookupItem> ownerLookup = ownerLookupResult.Value;

        CatalogProductLookupItem? ownerProduct = ownerLookup
            .FirstOrDefault(product => product.Id == offer.ProductId);

        Guid? ownerVendorId = ownerProduct?.VendorId;
        if (ownerProduct is not { IsActive: true }
            || ownerVendorId is not Guid ownerId || ownerId == Guid.Empty || ownerId != offer.VendorId)
        {
            return Result.Failure<VerifiedOfferQuoteResponse>(PricingErrors.CustomerStoreAccessDenied);
        }

        if (assignedBranches is not null && !assignedBranches.Contains(offer.VendorBranchId))
        {
            return Result.Failure<VerifiedOfferQuoteResponse>(PricingErrors.CustomerStoreAccessDenied);
        }

        if (vendorByBranch is not null
            && (!vendorByBranch.TryGetValue(offer.VendorBranchId, out Guid mappedVendorId)
                || mappedVendorId != offer.VendorId))
        {
            return Result.Failure<VerifiedOfferQuoteResponse>(PricingErrors.CustomerStoreAccessDenied);
        }

        if (visitorVendorBranchId is Guid visitorBranchId && offer.VendorBranchId != visitorBranchId)
        {
            return Result.Failure<VerifiedOfferQuoteResponse>(PricingErrors.VisitorBranchAccessDenied);
        }

        if (visitorProductIds is not null && !visitorProductIds.Contains(offer.ProductId))
        {
            return Result.Failure<VerifiedOfferQuoteResponse>(PricingErrors.VisitorProductAccessDenied);
        }

        DateTime atUtc = request.AtUtc ?? dateTimeProvider.UtcNow;
        EffectivePriceRow? price = await EffectivePriceSql.ResolveAsync(
            connection,
            request.VendorProductId,
            request.Quantity,
            request.CustomerId,
            request.StoreId,
            atUtc,
            cancellationToken);

        string pricingSource;
        string pricingReference;
        Guid priceId;
        decimal sellPrice;
        decimal unitCost;
        DateTime validFromUtc;
        DateTime? validUntilUtc;

        if (price is not null)
        {
            pricingSource = "vendor_price";
            pricingReference = $"vendor-price:{price.Id}";
            priceId = price.Id;
            sellPrice = price.Price;
            unitCost = price.UnitCost;
            validFromUtc = price.ValidFromUtc;
            validUntilUtc = price.ValidUntilUtc;
        }
        else
        {
            // Reuse the owner lookup above: its BasePrice is the lightweight
            // products/lookup raw price (never the by-ids card display net).
            decimal? basePrice = ownerProduct is { BasePrice: > 0 } ? ownerProduct.BasePrice : null;

            if (basePrice is null)
            {
                return Result.Failure<VerifiedOfferQuoteResponse>(PricingErrors.PriceNotFound);
            }

            pricingSource = BasePriceFallback.Source;
            pricingReference = $"base-price:{offer.ProductId}";
            priceId = Guid.Empty;
            sellPrice = basePrice.Value;
            unitCost = 0m;
            validFromUtc = BasePriceFallback.StableValidFromUtc;
            validUntilUtc = null;
        }
        string restrictionSql =
            $"""
                SELECT 
                    [Kind] AS {nameof(RestrictionRow.Kind)},
                    [MethodId] AS {nameof(RestrictionRow.MethodId)}
                FROM [pricing].VendorBranchMethodRestrictions
                WHERE [VendorBranchId] = @VendorBranchId
            """;
        List<RestrictionRow> restrictions = (await connection.QueryAsync<RestrictionRow>(
            new CommandDefinition(restrictionSql, new { offer.VendorBranchId }, cancellationToken: cancellationToken))).AsList();

        Guid[] payments = Methods(restrictions, nameof(BranchMethodKind.Payment));
        Guid[] deliveries = Methods(restrictions, nameof(BranchMethodKind.Delivery));

        CatalogProductLookupItem? catalogProduct = request.IncludeDisplayPrice ? ownerProduct : null;
        OfferPriceResponse displayPrice = OfferPriceBreakdown.FromListed(sellPrice, catalogProduct);

        return new VerifiedOfferQuoteResponse(
            offer.Id,
            offer.ProductId,
            offer.VendorId,
            offer.VendorBranchId,
            priceId,
            sellPrice,
            unitCost,
            pricingSource,
            pricingReference,
            offer.VendorName,
            offer.VendorBranchName,
            "IRR",
            atUtc,
            validFromUtc,
            validUntilUtc,
            offer.MinimumQuantity,
            payments.Length == 0 ? null : payments,
            deliveries.Length == 0 ? null : deliveries,
            displayPrice);
    }

    private static Guid[] Methods(IReadOnlyList<RestrictionRow> restrictions, string kind) =>
        [.. restrictions.Where(x => x.Kind == kind).Select(x => x.MethodId).OrderBy(x => x)];

    private async Task<Result<IReadOnlyList<CustomerOrderableBranch>>> ResolveCurrentBranchesAsync(
        ResolveVerifiedOfferQuoteQuery request,
        Guid customerId,
        Guid storeId,
        CancellationToken cancellationToken)
    {
        if (request.UserId == Guid.Empty)
        {
            Result scope = await customerApi.EnsurePricingScopeAsync(
                customerId,
                storeId,
                request.UserId,
                cancellationToken);
            if (scope.IsFailure)
            {
                return Result.Failure<IReadOnlyList<CustomerOrderableBranch>>(
                    MapCustomerError(scope.Error, PricingErrors.InvalidPricingScope));
            }

            Result<IReadOnlyList<CustomerStoreVendorBranch>> mappings =
                await customerApi.GetStoreVendorBranchesAsync(storeId, cancellationToken);
            if (mappings.IsFailure)
            {
                return Result.Failure<IReadOnlyList<CustomerOrderableBranch>>(
                    MapCustomerError(mappings.Error, PricingErrors.InvalidPricingScope));
            }

            return mappings.Value
                .Select(branch => new CustomerOrderableBranch(branch.VendorBranchId, branch.VendorId))
                .ToArray();
        }

        Result<IReadOnlyList<CustomerOrderableBranch>> branches = await customerApi.GetOrderableBranchesAsync(
            request.UserId,
            customerId,
            storeId,
            delegated: request.IsVisitorSession,
            cancellationToken: cancellationToken);
        if (branches.IsFailure)
        {
            return Result.Failure<IReadOnlyList<CustomerOrderableBranch>>(
                MapCustomerError(branches.Error, PricingErrors.CustomerStoreAccessDenied));
        }

        return branches;
    }

    private static Error MapCustomerError(Error source, Error fallback)
    {
        if (source.Code.Contains("OrderableBranchAmbiguous", StringComparison.Ordinal))
        {
            return PricingErrors.OrderableBranchAmbiguous;
        }

        if (source.Code.Contains("OrderableBranchVendorMappingMissing", StringComparison.Ordinal))
        {
            return PricingErrors.OrderableBranchVendorMappingMissing;
        }

        return source.Code.Contains("InvalidPricingScope", StringComparison.Ordinal)
            ? PricingErrors.InvalidPricingScope
            : fallback;
    }

    private sealed record OfferRow(
        Guid Id,
        Guid ProductId,
        Guid VendorBranchId,
        int? MinimumQuantity,
        Guid VendorId,
        string VendorBranchName,
        string VendorName);

    private sealed record RestrictionRow(string Kind, Guid MethodId);
}
