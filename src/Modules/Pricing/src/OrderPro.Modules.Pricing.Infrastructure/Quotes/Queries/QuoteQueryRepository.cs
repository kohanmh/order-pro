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
using System.Text.Json;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;

namespace OrderPro.Modules.Pricing.Infrastructure.Quotes;

internal sealed class QuoteQueryRepository(IDapperQueryExecutor<PricingQueryModule> executor) : IQuoteQueryRepository
{
    public async Task<EffectivePriceRow?> ResolveAsync(Guid vendorProductId, int quantity, Guid? customerId, Guid? storeId, DateTime atUtc, CancellationToken cancellationToken)
    {
        const string sql = """
        SELECT TOP 1
            p.Id,
            p.VendorProductId,
            p.Price,
            p.UnitCost,
            p.MinimumQuantity,
            p.ValidFromUtc,
            p.ValidUntilUtc
        FROM [pricing].VendorPrices AS p
        WHERE p.VendorProductId = @VendorProductId
          AND p.IsActive = 1
          AND p.ValidFromUtc <= @AtUtc
          AND (p.ValidUntilUtc IS NULL OR p.ValidUntilUtc > @AtUtc)
          AND p.MinimumQuantity <= @Quantity
          AND (
                (p.CustomerId IS NULL AND p.StoreId IS NULL)
                OR (@CustomerId IS NOT NULL AND p.CustomerId = @CustomerId AND p.StoreId IS NULL)
                OR (@StoreId IS NOT NULL AND p.CustomerId = @CustomerId AND p.StoreId = @StoreId)
              )
        ORDER BY
            CASE
                WHEN @StoreId IS NOT NULL AND p.StoreId = @StoreId THEN 3
                WHEN @CustomerId IS NOT NULL AND p.CustomerId = @CustomerId AND p.StoreId IS NULL THEN 2
                ELSE 1
            END DESC,
            p.MinimumQuantity DESC,
            p.ValidFromUtc DESC,
            p.Id DESC;
        """;
        return await executor.QuerySingleOrDefaultAsync<EffectivePriceRow>(QueryConsistency.Strong, "pricing.ResolveEffectivePrice", sql,
            new { VendorProductId = vendorProductId, Quantity = quantity, CustomerId = customerId, StoreId = storeId, AtUtc = atUtc }, cancellationToken);
    }

    public async Task<IReadOnlyList<EffectivePriceMatch>> ResolveManyAsync(IReadOnlyCollection<EffectivePriceRequest> requests, Guid? customerId, Guid? storeId, DateTime atUtc, CancellationToken cancellationToken)
    {
        EffectivePriceRequest[] distinct = requests.Distinct().ToArray();
        if (distinct.Length == 0)
        {
            return [];
        }

        const string sql = """
            SELECT
                req.VendorProductId,
                req.Quantity,
                p.Id,
                p.Price,
                p.UnitCost,
                p.MinimumQuantity,
                p.ValidFromUtc,
                p.ValidUntilUtc
            FROM OPENJSON(@Requests)
            WITH (
                VendorProductId uniqueidentifier '$.VendorProductId',
                Quantity int '$.Quantity'
            ) AS req
            CROSS APPLY (
                SELECT TOP 1
                    price.Id,
                    price.Price,
                    price.UnitCost,
                    price.MinimumQuantity,
                    price.ValidFromUtc,
                    price.ValidUntilUtc
                FROM [pricing].VendorPrices AS price
                WHERE price.VendorProductId = req.VendorProductId
                  AND price.IsActive = 1
                  AND price.ValidFromUtc <= @AtUtc
                  AND (price.ValidUntilUtc IS NULL OR price.ValidUntilUtc > @AtUtc)
                  AND price.MinimumQuantity <= req.Quantity
                  AND (
                        (price.CustomerId IS NULL AND price.StoreId IS NULL)
                        OR (@CustomerId IS NOT NULL AND price.CustomerId = @CustomerId AND price.StoreId IS NULL)
                        OR (@StoreId IS NOT NULL AND price.CustomerId = @CustomerId AND price.StoreId = @StoreId)
                      )
                ORDER BY
                    CASE
                        WHEN @StoreId IS NOT NULL AND price.StoreId = @StoreId THEN 3
                        WHEN @CustomerId IS NOT NULL AND price.CustomerId = @CustomerId AND price.StoreId IS NULL THEN 2
                        ELSE 1
                    END DESC,
                    price.MinimumQuantity DESC,
                    price.ValidFromUtc DESC,
                    price.Id DESC
            ) AS p;
            """;
        return await executor.QueryAsync<EffectivePriceMatch>(QueryConsistency.Strong, "pricing.ResolveEffectivePrices", sql,
            new { Requests = JsonSerializer.Serialize(distinct), CustomerId = customerId, StoreId = storeId, AtUtc = atUtc }, cancellationToken);
    }

    public async Task<IReadOnlyList<ListOfferRow>> GetListOffersAsync(Guid[] productIds, Guid? vendorId, Guid? visitorVendorBranchId, bool hasAllowedBranches, Guid[] allowedVendorBranchIds, CancellationToken cancellationToken)
    {
        string sql = $"""
                    SELECT
                        vp.[Id]              AS {nameof(ListOfferRow.Id)},
                        vp.[ProductId]       AS {nameof(ListOfferRow.ProductId)},
                        vp.[MinimumQuantity] AS {nameof(ListOfferRow.MinimumQuantity)},
                        vp.[VendorBranchId]  AS {nameof(ListOfferRow.VendorBranchId)},
                        v.[Id]               AS {nameof(ListOfferRow.VendorId)},
                        CAST(NULL AS int)    AS {nameof(ListOfferRow.EffectiveQuantity)}
                    FROM [pricing].VendorProducts AS vp
                    INNER JOIN [pricing].VendorBranches AS vb ON vb.Id = vp.VendorBranchId
                    INNER JOIN [pricing].Vendors AS v ON v.Id = vb.VendorId
                    WHERE vp.[IsActive] = 1
                    AND vb.[IsActive] = 1
                    AND v.[IsActive] = 1
                    AND vp.[ProductId] IN @ProductIds
                    AND (@HasVendor = 0 OR v.[Id] = @VendorId)
                    AND (@HasVisitorBranch = 0 OR vp.[VendorBranchId] = @VisitorVendorBranchId)
                    AND (@HasAllowedBranches = 0 OR vp.[VendorBranchId] IN @AllowedVendorBranchIds)
                """;
        var parameters = new
        {
            ProductIds = productIds, HasVendor = vendorId is { } id && id != Guid.Empty ? 1 : 0, VendorId = vendorId ?? Guid.Empty,
            HasVisitorBranch = visitorVendorBranchId.HasValue ? 1 : 0, VisitorVendorBranchId = visitorVendorBranchId ?? Guid.Empty,
            HasAllowedBranches = hasAllowedBranches ? 1 : 0, AllowedVendorBranchIds = allowedVendorBranchIds.Length == 0 ? [Guid.Empty] : allowedVendorBranchIds
        };
        return await executor.QueryAsync<ListOfferRow>(QueryConsistency.Strong, "pricing.GetVendorListOffers", sql, parameters, cancellationToken);
    }

    public async Task<Dictionary<Guid, Guid>> LoadProductIdsAsync(Guid[] vendorProductIds, CancellationToken cancellationToken)
    {
        if (vendorProductIds.Length == 0)
        {
            return [];
        }

        string sql = """
            SELECT
                [Id],
                [ProductId]
            FROM [pricing].VendorProducts
            WHERE [Id] IN @Ids
            """;
        IReadOnlyList<(Guid Id, Guid ProductId)> rows = await executor.QueryAsync<(Guid Id, Guid ProductId)>(
            QueryConsistency.Strong, "pricing.LoadProductIds", sql, new { Ids = vendorProductIds }, cancellationToken);
        return rows.ToDictionary(x => x.Id, x => x.ProductId);
    }

    public async Task<List<ScopedOfferRow>> GetScopedOffersAsync(ResolveProductOffersQueryHandler.OfferScopePair[] pairs, CancellationToken cancellationToken)
    {
        const string sql = """
                SELECT
                    vp.Id,
                    vp.ProductId,
                    vp.VendorBranchId,
                    NULLIF(vp.MinimumQuantity, 0) AS MinimumQuantity,
                    vb.VendorId,
                    vb.Name AS VendorBranchName,
                    v.Name AS VendorName
                FROM OPENJSON(@Pairs)
                WITH (
                    ProductId uniqueidentifier '$.ProductId',
                    VendorBranchId uniqueidentifier '$.VendorBranchId',
                    VendorId uniqueidentifier '$.VendorId'
                ) AS pair
                INNER JOIN [pricing].VendorProducts AS vp
                    ON vp.ProductId = pair.ProductId
                    AND vp.VendorBranchId = pair.VendorBranchId
                INNER JOIN [pricing].VendorBranches AS vb
                    ON vb.Id = vp.VendorBranchId
                    AND vb.VendorId = pair.VendorId
                INNER JOIN [pricing].Vendors AS v ON v.Id = vb.VendorId
                WHERE vp.IsActive = 1
                  AND vb.IsActive = 1
                  AND v.IsActive = 1
                """;
        return (await executor.QueryAsync<ScopedOfferRow>(QueryConsistency.Strong, "pricing.GetScopedOffers", sql, new { Pairs = JsonSerializer.Serialize(pairs) }, cancellationToken)).ToList();
    }

    public async Task<List<ScopedRestrictionRow>> GetScopedRestrictionsAsync(Guid[] ids, CancellationToken cancellationToken)
    {
        string sql = """
                SELECT
                    [VendorBranchId],
                    [Kind],
                    [MethodId]
                FROM [pricing].VendorBranchMethodRestrictions
                WHERE [VendorBranchId] IN @Ids
                """;
        return (await executor.QueryAsync<ScopedRestrictionRow>(QueryConsistency.Strong, "pricing.GetScopedRestrictions", sql, new { Ids = ids }, cancellationToken)).ToList();
    }

    public async Task<IReadOnlyList<CustomerOrderableBranch>> LoadOrderableBranchesAsync(Guid[] branchIds, CancellationToken cancellationToken)
    {
        const string sql = $"""
                SELECT
                    vb.[Id] AS {nameof(CustomerOrderableBranch.VendorBranchId)},
                    vb.[VendorId] AS {nameof(CustomerOrderableBranch.VendorId)}
                FROM [pricing].VendorBranches AS vb
                INNER JOIN [pricing].Vendors AS v ON v.[Id] = vb.[VendorId]
                WHERE vb.[Id] IN @BranchIds
                  AND vb.[IsActive] = 1
                  AND v.[IsActive] = 1
                """;
        return await executor.QueryAsync<CustomerOrderableBranch>(QueryConsistency.Strong, "pricing.LoadOrderableBranches", sql, new { BranchIds = branchIds }, cancellationToken);
    }

    public async Task<VerifiedOfferRow?> GetVerifiedOfferAsync(Guid vendorProductId, CancellationToken cancellationToken)
    {
        const string sql = $"""
            SELECT
                vp.[Id] AS {nameof(VerifiedOfferRow.Id)},
                vp.[ProductId] AS {nameof(VerifiedOfferRow.ProductId)},
                vp.[VendorBranchId] AS {nameof(VerifiedOfferRow.VendorBranchId)},
                NULLIF(vp.[MinimumQuantity], 0) AS {nameof(VerifiedOfferRow.MinimumQuantity)},
                vb.[VendorId] AS {nameof(VerifiedOfferRow.VendorId)},
                vb.[Name] AS {nameof(VerifiedOfferRow.VendorBranchName)},
                v.[Name] AS {nameof(VerifiedOfferRow.VendorName)}
            FROM [pricing].VendorProducts AS vp
            INNER JOIN [pricing].VendorBranches AS vb ON vb.[Id] = vp.[VendorBranchId]
            INNER JOIN [pricing].Vendors AS v ON v.[Id] = vb.[VendorId]
            WHERE vp.[Id] = @VendorProductId
              AND vp.[IsActive] = 1
              AND vb.[IsActive] = 1
              AND v.[IsActive] = 1;
            """;
        return await executor.QuerySingleOrDefaultAsync<VerifiedOfferRow>(QueryConsistency.Strong, "pricing.GetVerifiedOffer", sql, new { VendorProductId = vendorProductId }, cancellationToken);
    }

    public async Task<List<VerifiedRestrictionRow>> GetVerifiedRestrictionsAsync(Guid vendorBranchId, CancellationToken cancellationToken)
    {
        string sql = $"""
                SELECT
                    [Kind] AS {nameof(VerifiedRestrictionRow.Kind)},
                    [MethodId] AS {nameof(VerifiedRestrictionRow.MethodId)}
                FROM [pricing].VendorBranchMethodRestrictions
                WHERE [VendorBranchId] = @VendorBranchId
            """;
        return (await executor.QueryAsync<VerifiedRestrictionRow>(QueryConsistency.Strong, "pricing.GetVerifiedRestrictions", sql, new { VendorBranchId = vendorBranchId }, cancellationToken)).ToList();
    }

    public async Task<Dictionary<Guid, VerifiedOffersRow>> GetVerifiedOffersAsync(Guid[] offerIds, CancellationToken cancellationToken)
    {
        const string sql = $"""
            SELECT
                vp.[Id] AS {nameof(VerifiedOffersRow.Id)},
                vp.[ProductId] AS {nameof(VerifiedOffersRow.ProductId)},
                vp.[VendorBranchId] AS {nameof(VerifiedOffersRow.VendorBranchId)},
                NULLIF(vp.[MinimumQuantity], 0) AS {nameof(VerifiedOffersRow.MinimumQuantity)},
                vb.[VendorId] AS {nameof(VerifiedOffersRow.VendorId)},
                vb.[Name] AS {nameof(VerifiedOffersRow.VendorBranchName)},
                v.[Name] AS {nameof(VerifiedOffersRow.VendorName)}
            FROM [pricing].VendorProducts AS vp
            INNER JOIN [pricing].VendorBranches AS vb ON vb.[Id] = vp.[VendorBranchId]
            INNER JOIN [pricing].Vendors AS v ON v.[Id] = vb.[VendorId]
            WHERE vp.[Id] IN @OfferIds
              AND vp.[IsActive] = 1
              AND vb.[IsActive] = 1
              AND v.[IsActive] = 1;
            """;
        return (await executor.QueryAsync<VerifiedOffersRow>(QueryConsistency.Strong, "pricing.GetVerifiedOffers", sql, new { OfferIds = offerIds }, cancellationToken)).ToDictionary(offer => offer.Id);
    }

    public async Task<List<VerifiedRestrictionsRow>> GetVerifiedRestrictionsManyAsync(Guid[] branchIds, CancellationToken cancellationToken)
    {
        const string sql = $"""
            SELECT
                [VendorBranchId] AS {nameof(VerifiedRestrictionsRow.VendorBranchId)},
                [Kind] AS {nameof(VerifiedRestrictionsRow.Kind)},
                [MethodId] AS {nameof(VerifiedRestrictionsRow.MethodId)}
            FROM [pricing].VendorBranchMethodRestrictions
            WHERE [VendorBranchId] IN @BranchIds
            """;
        return (await executor.QueryAsync<VerifiedRestrictionsRow>(QueryConsistency.Strong, "pricing.GetVerifiedRestrictionsMany", sql, new { BranchIds = branchIds }, cancellationToken)).ToList();
    }
}