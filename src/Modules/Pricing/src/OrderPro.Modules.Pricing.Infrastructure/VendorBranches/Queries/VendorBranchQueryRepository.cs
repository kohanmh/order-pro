using OrderPro.BuildingBlocks.Application.Data;
using MethodRestrictionRow = OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetVendorBranchMethodRestrictions.GetVendorBranchMethodRestrictionsQueryHandler.RestrictionRow;
using OfferProductRow = OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetActiveBranchProductIds.GetActiveBranchProductIdsQueryHandler.OfferProductRow;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetActiveBranchProductIds;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetActiveBranchProducts;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetAdminVendorBranch;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetAdminVendorBranches;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetBranchCoverage;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetVendorBranchMethodRestrictions;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.LookupVendorBranches;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.MatchBranchCoverage;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.SearchVendorBranches;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.SearchVendorBranchIds;
using SearchBranchRow = OrderPro.Modules.Pricing.Application.VendorBranches.Queries.SearchVendorBranches.SearchVendorBranchesQueryHandler.BranchRow;

using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries;

namespace OrderPro.Modules.Pricing.Infrastructure.VendorBranches;

internal sealed class VendorBranchQueryRepository(IDapperQueryExecutor<PricingQueryModule> executor) : IVendorBranchQueryRepository
{
    public async Task<List<OfferProductRow>> GetActiveBranchProductIdsAsync(Guid[] branchIds, Guid? vendorId, Guid[]? productIds, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT DISTINCT vp.[ProductId], vb.[VendorId]
            FROM [pricing].[VendorProducts] AS vp
            INNER JOIN [pricing].[VendorBranches] AS vb ON vb.[Id] = vp.[VendorBranchId]
            INNER JOIN [pricing].[Vendors] AS v ON v.[Id] = vb.[VendorId]
            WHERE vp.[VendorBranchId] IN @BranchIds
              AND (@HasVendor = 0 OR vb.[VendorId] = @VendorId)
              AND (@HasProducts = 0 OR vp.[ProductId] IN @ProductIds)
              AND vp.[IsActive] = 1
              AND vb.[IsActive] = 1
              AND v.[IsActive] = 1;
            """;
        return (await executor.QueryAsync<OfferProductRow>(QueryConsistency.Strong, "pricing.GetActiveBranchProductIds", sql, new { BranchIds = branchIds, HasVendor = vendorId.HasValue ? 1 : 0, VendorId = vendorId ?? Guid.Empty, HasProducts = productIds is null ? 0 : 1, ProductIds = productIds ?? [Guid.Empty] }, cancellationToken)).ToList();
    }

    public async Task<List<ActiveBranchProductResponse>> GetActiveBranchProductsAsync(Guid[] branchIds, Guid? vendorProductId, Guid[]? productIds, CancellationToken cancellationToken)
    {
        string sql =
            $"""
            SELECT DISTINCT
                v.[Id] AS {nameof(ActiveBranchProductResponse.VendorId)},
                vp.[VendorBranchId] AS {nameof(ActiveBranchProductResponse.VendorBranchId)},
                vp.[ProductId] AS {nameof(ActiveBranchProductResponse.ProductId)},
                vp.[Id] AS {nameof(ActiveBranchProductResponse.VendorProductId)},
                NULLIF(vp.[MinimumQuantity], 0) AS {nameof(ActiveBranchProductResponse.MinimumQuantity)}
            FROM [pricing].[VendorProducts] AS vp
            INNER JOIN [pricing].[VendorBranches] AS vb ON vb.[Id] = vp.[VendorBranchId]
            INNER JOIN [pricing].[Vendors] AS v ON v.[Id] = vb.[VendorId]
            WHERE vp.[VendorBranchId] IN @VendorBranchIds
              AND (@VendorProductId IS NULL OR vp.[Id] = @VendorProductId)
              AND (@FilterProducts = 0 OR vp.[ProductId] IN @ProductIds)
              AND vp.[IsActive] = 1
              AND vb.[IsActive] = 1
              AND v.[IsActive] = 1;
            """;
        return (await executor.QueryAsync<ActiveBranchProductResponse>(QueryConsistency.Strong, "pricing.GetActiveBranchProducts", sql, new { VendorBranchIds = branchIds, VendorProductId = vendorProductId, FilterProducts = productIds is null ? 0 : 1, ProductIds = productIds ?? [Guid.Empty] }, cancellationToken)).ToList();
    }

    public async Task<(BranchRow? Header, IReadOnlyList<RestrictionRow> Rows)> GetAdminVendorBranchAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql =
            $"""
            SELECT
                b.[Id] AS {nameof(BranchRow.Id)},
                b.[VendorId] AS {nameof(BranchRow.VendorId)},
                b.[Name] AS {nameof(BranchRow.Name)},
                b.[Code] AS {nameof(BranchRow.Code)},
                b.[Phone] AS {nameof(BranchRow.Phone)},
                b.[Address] AS {nameof(BranchRow.Address)},
                b.[IsActive] AS {nameof(BranchRow.IsActive)},
                b.[RowVersion] AS {nameof(BranchRow.RowVersion)},
                v.[Name] AS {nameof(BranchRow.VendorName)}
            FROM [pricing].VendorBranches AS b
            LEFT JOIN [pricing].Vendors AS v ON v.Id = b.VendorId
            WHERE b.Id = @Id;

            SELECT
                VendorBranchId AS {nameof(RestrictionRow.VendorBranchId)},
                Kind AS {nameof(RestrictionRow.Kind)},
                MethodId AS {nameof(RestrictionRow.MethodId)}
            FROM [pricing].VendorBranchMethodRestrictions
            WHERE VendorBranchId = @Id;
            """;
        (IReadOnlyList<BranchRow> First, IReadOnlyList<RestrictionRow> Next) result = await executor.QueryBatchAsync(QueryConsistency.Eventual, "pricing.GetAdminVendorBranch", sql, new { Id = id },
            QueryResultSet.Read<BranchRow>().Then(QueryResultSet.Read<RestrictionRow>()), cancellationToken);
        return (result.First.SingleOrDefault(), result.Next);
    }

    public async Task<(IReadOnlyList<VendorBranchListRow> Rows, int TotalCount)> GetAdminVendorBranchesAsync(GetAdminVendorBranchesQueryHandler.Parameters parameters, CancellationToken cancellationToken)
    {
        const string dataSql =
            $"""
            SELECT
                b.[Id],
                b.[Name],
                b.[Code],
                b.[IsActive],
                b.[RowVersion],
                v.[Id] AS VendorId,
                v.[Name] AS VendorName
            FROM [pricing].VendorBranches AS b
            LEFT JOIN [pricing].Vendors AS v ON v.Id = b.VendorId
            WHERE
                (@VendorId IS NULL OR b.VendorId = @VendorId)
                AND (@IsActive IS NULL OR b.IsActive = @IsActive)
                AND (
                    @Search IS NULL
                    OR @Search = ''
                    OR b.Name LIKE '%' + @Search + '%'
                    OR b.Code LIKE '%' + @Search + '%'
                    OR v.Name LIKE '%' + @Search + '%'
                )
            ORDER BY b.[Name] ASC
            OFFSET @Skip ROWS
            FETCH NEXT @Take ROWS ONLY;
            """;
        IReadOnlyList<VendorBranchListRow> rows = await executor.QueryMappedAsync<VendorBranchListRow, VendorJoin, VendorBranchListRow>(
            QueryConsistency.Eventual, "pricing.GetAdminVendorBranches", dataSql, parameters,
            (branch, vendor) => { branch.Vendor = vendor; return branch; },
            nameof(VendorJoin.VendorId), cancellationToken);

        const string countSql =
            """
            SELECT COUNT(*)
            FROM [pricing].VendorBranches AS b
            LEFT JOIN [pricing].Vendors AS v ON v.Id = b.VendorId
            WHERE
                (@VendorId IS NULL OR b.VendorId = @VendorId)
                AND (@IsActive IS NULL OR b.IsActive = @IsActive)
                AND (
                    @Search IS NULL
                    OR @Search = ''
                    OR b.Name LIKE '%' + @Search + '%'
                    OR b.Code LIKE '%' + @Search + '%'
                    OR v.Name LIKE '%' + @Search + '%'
                );
            """;
        int total = await executor.ExecuteScalarAsync<int>(QueryConsistency.Eventual, "pricing.CountVendorBranches", countSql, parameters, cancellationToken);
        return (rows, total);
    }

    public async Task<List<BranchCoverageResponse>> GetBranchCoverageAsync(Guid branchId, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT b.Id, b.Name, CASE WHEN b.Id = @BranchId THEN b.CoverageDraft END AS Draft,
                   b.PublishedCoverage AS Published, b.CoveragePublishedAtUtc AS PublishedAtUtc,
                   b.CoveragePublishedBy AS PublishedBy
            FROM [pricing].VendorBranches b
            WHERE b.VendorId = (SELECT VendorId FROM [pricing].VendorBranches WHERE Id = @BranchId)
              AND (b.Id = @BranchId OR b.PublishedCoverage IS NOT NULL)
            ORDER BY b.Name;
            """;
        return (await executor.QueryAsync<BranchCoverageResponse>(QueryConsistency.Strong, "pricing.GetBranchCoverage", sql, new { BranchId = branchId }, cancellationToken)).ToList();
    }

    public async Task<IReadOnlyList<BranchCoverageMatchResponse>> MatchBranchCoverageAsync(decimal longitude, decimal latitude, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT v.Id AS VendorId, v.Name AS VendorName, candidates.CandidateCount,
                   CASE WHEN candidates.CandidateCount = 1 THEN candidates.BranchId END AS BranchId,
                   CASE WHEN candidates.CandidateCount = 1 THEN candidates.BranchName END AS BranchName
            FROM [pricing].Vendors v
            CROSS APPLY (
                SELECT COUNT(*) AS CandidateCount, CONVERT(uniqueidentifier, MIN(CONVERT(char(36), b.Id))) AS BranchId,
                       MIN(b.Name) AS BranchName
                FROM [pricing].VendorBranches b
                WHERE b.VendorId = v.Id AND b.IsActive = 1 AND b.PublishedCoverageWkt IS NOT NULL
                  AND geometry::STGeomFromText(b.PublishedCoverageWkt, 4326).STIntersects(geometry::Point(@Longitude, @Latitude, 4326)) = 1
            ) candidates
            WHERE v.IsActive = 1
            ORDER BY v.Name, v.Id;
            """;
        return await executor.QueryAsync<BranchCoverageMatchResponse>(QueryConsistency.Strong, "pricing.MatchBranchCoverage", sql, new { Longitude = longitude, Latitude = latitude }, cancellationToken);
    }

    public async Task<(GetVendorBranchMethodRestrictionsQueryHandler.BranchRow? Header, IReadOnlyList<MethodRestrictionRow> Rows)> GetVendorBranchMethodRestrictionsAsync(Guid branchId, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT b.Id
            FROM [pricing].VendorBranches AS b
            WHERE b.Id = @VendorBranchId;

            SELECT Kind, MethodId
            FROM [pricing].VendorBranchMethodRestrictions
            WHERE VendorBranchId = @VendorBranchId;
            """;
        (IReadOnlyList<GetVendorBranchMethodRestrictionsQueryHandler.BranchRow> First, IReadOnlyList<MethodRestrictionRow> Next) result = await executor.QueryBatchAsync(QueryConsistency.Strong, "pricing.GetVendorBranchMethodRestrictions", sql, new { VendorBranchId = branchId },
            QueryResultSet.Read<GetVendorBranchMethodRestrictionsQueryHandler.BranchRow>().Then(QueryResultSet.Read<MethodRestrictionRow>()), cancellationToken);
        return (result.First.SingleOrDefault(), result.Next);
    }

    public async Task<IReadOnlyList<Guid>> GetVendorBranchProductIdsAsync(Guid branchId, CancellationToken cancellationToken)
    {
        const string sql = """
                SELECT DISTINCT vp.ProductId
                FROM [pricing].VendorProducts AS vp
                INNER JOIN [pricing].VendorBranches AS vb ON vb.Id = vp.VendorBranchId
                INNER JOIN [pricing].Vendors AS v ON v.Id = vb.VendorId
                WHERE vp.VendorBranchId = @VendorBranchId
                  AND vp.IsActive = 1
                  AND vb.IsActive = 1
                  AND v.IsActive = 1;
                """;
        return await executor.QueryAsync<Guid>(QueryConsistency.Strong, "pricing.GetVendorBranchProductIds", sql, new { VendorBranchId = branchId }, cancellationToken);
    }

    public async Task<IReadOnlyList<VendorBranchLookupResponse>> LookupVendorBranchesAsync(Guid[] ids, CancellationToken cancellationToken)
    {
        const string sql =
            $"""
            SELECT
                b.[Id] AS {nameof(VendorBranchLookupResponse.Id)},
                b.[Name] AS {nameof(VendorBranchLookupResponse.Name)},
                b.[Code] AS {nameof(VendorBranchLookupResponse.Code)},
                v.[Id]   AS {nameof(VendorBranchLookupResponse.VendorId)},
                v.[Name] AS {nameof(VendorBranchLookupResponse.VendorName)},
                b.[IsActive] AS {nameof(VendorBranchLookupResponse.IsActive)}
            FROM [pricing].[VendorBranches] AS b
            INNER JOIN [pricing].[Vendors] AS v ON v.[Id] = b.[VendorId]
            WHERE b.[Id] IN @Ids;
            """;
        return await executor.QueryAsync<VendorBranchLookupResponse>(QueryConsistency.Eventual, "pricing.LookupVendorBranches", sql, new { Ids = ids }, cancellationToken);
    }

    public async Task<IReadOnlyList<Guid>> SearchVendorBranchIdsAsync(string term, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT TOP (200) b.[Id]
            FROM [pricing].VendorBranches AS b
            LEFT JOIN [pricing].Vendors AS v ON v.[Id] = b.[VendorId]
            WHERE
                LOWER(b.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                OR LOWER(b.[Code]) LIKE N'%' + LOWER(@Search) + N'%'
                OR CONVERT(nvarchar(36), b.[Id]) LIKE N'%' + @Search + N'%'
                OR LOWER(ISNULL(v.[Name], N'')) LIKE N'%' + LOWER(@Search) + N'%'
            ORDER BY b.[Name] ASC, b.[Id] ASC;
            """;
        return await executor.QueryAsync<Guid>(QueryConsistency.Eventual, "pricing.SearchVendorBranchIds", sql, new { Search = term }, cancellationToken);
    }

    public async Task<List<SearchBranchRow>> SearchVendorBranchesAsync(Guid? vendorId, string? search, string? cursorName, Guid? cursorId, int take, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                b.[Id],
                b.[VendorId],
                b.[Name],
                b.[Code]
            FROM [pricing].VendorBranches AS b
            WHERE b.[IsActive] = 1
              AND (@VendorId IS NULL OR b.[VendorId] = @VendorId)
              AND (
                    @Search IS NULL
                    OR LOWER(b.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(b.[Code]) LIKE N'%' + LOWER(@Search) + N'%'
                  )
              AND (
                    @CursorName IS NULL
                    OR b.[Name] > @CursorName
                    OR (
                        b.[Name] = @CursorName
                        AND b.[Id] > @CursorId
                    )
                  )
            ORDER BY
                b.[Name] ASC,
                b.[Id] ASC
            OFFSET 0 ROWS
            FETCH NEXT @Take ROWS ONLY;
            """;
        return (await executor.QueryAsync<SearchBranchRow>(QueryConsistency.Eventual, "pricing.SearchVendorBranches", sql, new { VendorId = vendorId, Search = search, CursorName = cursorName, CursorId = cursorId, Take = take }, cancellationToken)).ToList();
    }
}