using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Inventory.Application.PurchaseReceipts.Queries.GetPurchaseReceipts;

internal sealed class GetPurchaseReceiptsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IPricingApi pricingApi)
    : IQueryHandler<GetPurchaseReceiptsQuery, PaginatedResult<PurchaseReceiptResponse>>
{
    public async Task<Result<PaginatedResult<PurchaseReceiptResponse>>> Handle(
        GetPurchaseReceiptsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        Guid[] matchedBranchIds = [];
        if (search is not null)
        {
            matchedBranchIds =
            [
                .. (await pricingApi.SearchVendorBranchIdsAsync(search, cancellationToken))
                    .Where(id => id != Guid.Empty)
                    .Distinct()
            ];
        }

        bool hasBranchMatch = matchedBranchIds.Length > 0;
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        var filter = new
        {
            request.Status,
            request.WarehouseId,
            Search = search,
            HasBranchMatch = hasBranchMatch ? 1 : 0,
            BranchIds = hasBranchMatch ? matchedBranchIds : [Guid.Empty]
        };

        const string fromSql =
            """
            FROM [inventory].[PurchaseReceipts] AS r
            INNER JOIN [inventory].[Warehouses] AS w ON w.[Id] = r.[WarehouseId]
            WHERE (@Status IS NULL OR r.[Status] = @Status)
              AND (@WarehouseId IS NULL OR r.[WarehouseId] = @WarehouseId)
              AND (
                    @Search IS NULL
                    OR r.[ReceiptNumber] LIKE N'%' + @Search + N'%'
                    OR r.[Status] LIKE N'%' + @Search + N'%'
                    OR w.[Name] LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), r.[Id]) LIKE N'%' + @Search + N'%'
                    OR (@HasBranchMatch = 1 AND r.[VendorBranchId] IN @BranchIds)
                  )
            """;

        string countSql = $"SELECT COUNT(*) {fromSql}";
        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            countSql,
            filter,
            cancellationToken: cancellationToken));

        string listSql =
            $"""
            SELECT
                r.[Id] AS {nameof(PurchaseReceiptMapping.ReceiptRow.Id)},
                r.[ReceiptNumber] AS {nameof(PurchaseReceiptMapping.ReceiptRow.ReceiptNumber)},
                r.[WarehouseId] AS {nameof(PurchaseReceiptMapping.ReceiptRow.WarehouseId)},
                r.[VendorBranchId] AS {nameof(PurchaseReceiptMapping.ReceiptRow.VendorBranchId)},
                r.[Status] AS {nameof(PurchaseReceiptMapping.ReceiptRow.Status)},
                r.[ReceivedAtUtc] AS {nameof(PurchaseReceiptMapping.ReceiptRow.ReceivedAtUtc)},
                r.[PostedAtUtc] AS {nameof(PurchaseReceiptMapping.ReceiptRow.PostedAtUtc)},
                (SELECT COUNT(*) FROM [inventory].[PurchaseReceiptLines] AS l WHERE l.[ReceiptId] = r.[Id])
                    AS {nameof(PurchaseReceiptMapping.ReceiptRow.LineCount)},
                r.[RowVersion] AS {nameof(PurchaseReceiptMapping.ReceiptRow.RowVersion)},
                w.[Name] AS {nameof(PurchaseReceiptMapping.ReceiptRow.WarehouseName)}
            {fromSql}
            ORDER BY r.[CreatedAtUtc] DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<PurchaseReceiptMapping.ReceiptRow> rows = (await connection.QueryAsync<PurchaseReceiptMapping.ReceiptRow>(
            new CommandDefinition(
                listSql,
                new
                {
                    filter.Status,
                    filter.WarehouseId,
                    filter.Search,
                    filter.HasBranchMatch,
                    filter.BranchIds,
                    Offset = (page - 1) * pageSize,
                    PageSize = pageSize
                },
                cancellationToken: cancellationToken))).AsList();

        Guid[] branchIds = [.. rows.Select(row => row.VendorBranchId).Where(id => id != Guid.Empty).Distinct()];
        Dictionary<Guid, string> branchNames = await LoadBranchNamesAsync(pricingApi, branchIds, cancellationToken);

        return new PaginatedResult<PurchaseReceiptResponse>(
            [.. rows.Select(row => PurchaseReceiptMapping.Map(row, replayed: false, branchNames))],
            page,
            pageSize,
            totalCount);
    }

    private static async Task<Dictionary<Guid, string>> LoadBranchNamesAsync(
        IPricingApi pricingApi,
        Guid[] branchIds,
        CancellationToken cancellationToken)
    {
        if (branchIds.Length == 0)
        {
            return [];
        }

        IReadOnlyList<PricingVendorBranchLookup> items =
            await pricingApi.LookupVendorBranchesAsync(branchIds, cancellationToken);

        return items
            .Where(item => item.Id != Guid.Empty)
            .GroupBy(item => item.Id)
            .ToDictionary(group => group.Key, group => group.First().Name);
    }
}
