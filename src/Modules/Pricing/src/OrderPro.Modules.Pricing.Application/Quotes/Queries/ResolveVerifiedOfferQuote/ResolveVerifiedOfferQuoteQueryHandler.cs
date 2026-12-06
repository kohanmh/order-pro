using OrderPro.Modules.Pricing.Domain;
using OrderPro.Modules.Pricing.Domain.VendorBranches;
using OrderPro.Modules.Pricing.Domain.VendorProducts;
using OrderPro.Modules.Pricing.Application.Abstractions.Catalog;
using OrderPro.Modules.Pricing.Application.Abstractions.Customers;
using OrderPro.Modules.Pricing.Application.Quotes.Queries.Shared;

namespace OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveVerifiedOfferQuote;

internal sealed class ResolveVerifiedOfferQuoteQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomersClient customersClient,
    ICatalogClient catalogClient,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<ResolveVerifiedOfferQuoteQuery, VerifiedOfferQuoteResponse>
{
    public async Task<Result<VerifiedOfferQuoteResponse>> Handle(
        ResolveVerifiedOfferQuoteQuery request,
        CancellationToken cancellationToken)
    {
        HashSet<Guid>? assignedBranches = null;
        if (request.ValidatedCartBranchId is Guid validatedCartBranchId)
        {
            if (validatedCartBranchId == Guid.Empty
                || request.CustomerId is not Guid customerId || customerId == Guid.Empty
                || request.StoreId is not Guid storeId || storeId == Guid.Empty)
            {
                return Result.Failure<VerifiedOfferQuoteResponse>(PricingErrors.InvalidPricingScope);
            }

            assignedBranches = [validatedCartBranchId];
        }
        else if (request.StoreId is Guid storeId && storeId != Guid.Empty)
        {
            if (request.CustomerId is not Guid customerId || customerId == Guid.Empty)
            {
                return Result.Failure<VerifiedOfferQuoteResponse>(PricingErrors.InvalidPricingScope);
            }

            Result<IReadOnlyList<Guid>> branches = await customersClient.GetOrderableVendorBranchIdsAsync(
                customerId,
                storeId,
                request.AccessToken,
                cancellationToken);
            if (branches.IsFailure)
            {
                return Result.Failure<VerifiedOfferQuoteResponse>(branches.Error);
            }

            assignedBranches =
            [
                .. branches.Value
                    .Where(id => id != Guid.Empty)
                    .Distinct()
            ];
        }
        else
        {
            Result scope = await customersClient.EnsurePricingScopeAsync(
                request.CustomerId,
                request.StoreId,
                request.AccessToken,
                cancellationToken);

            if (scope.IsFailure)
            {
                return Result.Failure<VerifiedOfferQuoteResponse>(scope.Error);
            }
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string offerSql =
            """
            SELECT
                vp.Id,
                vp.ProductId,
                vp.VendorBranchId,
                NULLIF(vp.MinimumQuantity, 0) AS MinimumQuantity,
                vb.VendorId,
                vb.Name AS VendorBranchName,
                v.Name AS VendorName
            FROM [pricing].VendorProducts AS vp
            INNER JOIN [pricing].VendorBranches AS vb ON vb.Id = vp.VendorBranchId
            INNER JOIN [pricing].Vendors AS v ON v.Id = vb.VendorId
            WHERE vp.Id = @VendorProductId
              AND vp.IsActive = 1
              AND vb.IsActive = 1
              AND v.IsActive = 1;
            """;

        OfferRow? offer = await connection.QuerySingleOrDefaultAsync<OfferRow>(new CommandDefinition(
            offerSql,
            new { request.VendorProductId }, cancellationToken: cancellationToken));

        if (offer is null)
        {
            return Result.Failure<VerifiedOfferQuoteResponse>(VendorProductErrors.NotFound(request.VendorProductId));
        }

        // Catalog.Product.VendorId owns the product: an offer under another
        // vendor (or a product without a valid owner) is not orderable.
        // This same lookup carries BasePrice, so the base-price fallback below
        // reuses it instead of issuing a second Catalog lookup.
        IReadOnlyList<ProductLookupDto> ownerLookup =
            await catalogClient.LookupProductsAsync([offer.ProductId], cancellationToken);
        ProductLookupDto? ownerProduct = ownerLookup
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

        if (request.VisitorVendorBranchId is Guid visitorBranchId
            && offer.VendorBranchId != visitorBranchId)
        {
            return Result.Failure<VerifiedOfferQuoteResponse>(PricingErrors.VisitorBranchAccessDenied);
        }

        if (request.VisitorProductIds is not null
            && !request.VisitorProductIds.Contains(offer.ProductId))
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
            decimal? basePrice = ownerProduct is { BasePrice: > 0 }
                ? ownerProduct.BasePrice
                : null;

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

        List<RestrictionRow> restrictions = (await connection.QueryAsync<RestrictionRow>(new CommandDefinition(
            """
            SELECT Kind, MethodId
            FROM [pricing].VendorBranchMethodRestrictions
            WHERE VendorBranchId = @VendorBranchId
            """,
            new { offer.VendorBranchId }, cancellationToken: cancellationToken))).AsList();

        Guid[] payments = Methods(restrictions, nameof(BranchMethodKind.Payment));
        Guid[] deliveries = Methods(restrictions, nameof(BranchMethodKind.Delivery));

        ProductLookupDto? catalogProduct = null;
        if (request.IncludeDisplayPrice)
        {
            IReadOnlyList<ProductLookupDto> catalogProducts = await catalogClient.GetProductsAsync(
                [offer.ProductId],
                request.CustomerId,
                request.StoreId,
                cancellationToken);
            catalogProduct = catalogProducts.FirstOrDefault(x => x.Id == offer.ProductId);
        }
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
