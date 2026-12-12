using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Inventory.Domain.Documents;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Inventory.Application.PurchaseReceipts.Queries.GetPurchaseReceipt;

internal sealed class GetPurchaseReceiptQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICatalogApi catalog,
    IPricingApi pricingApi)
    : IQueryHandler<GetPurchaseReceiptQuery, PurchaseReceiptDetailResponse>
{
    public async Task<Result<PurchaseReceiptDetailResponse>> Handle(
        GetPurchaseReceiptQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        string headerSql =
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
            FROM [inventory].[PurchaseReceipts] AS r
            INNER JOIN [inventory].[Warehouses] AS w ON w.[Id] = r.[WarehouseId]
            WHERE r.[Id] = @ReceiptId;
            """;

        PurchaseReceiptMapping.ReceiptRow? header =
            await connection.QuerySingleOrDefaultAsync<PurchaseReceiptMapping.ReceiptRow>(new CommandDefinition(
                headerSql,
                new { request.ReceiptId },
                cancellationToken: cancellationToken));

        if (header is null)
        {
            return Result.Failure<PurchaseReceiptDetailResponse>(InventoryDocumentErrors.ReceiptNotFound(request.ReceiptId));
        }

        // SQL `date` maps to DateTime with Dapper; DateOnly on the response DTO throws.
        string lineSql =
            $"""
            SELECT
                l.[Id] AS {nameof(LineRow.Id)},
                l.[ProductId] AS {nameof(LineRow.ProductId)},
                l.[Quantity] AS {nameof(LineRow.Quantity)},
                l.[LotNumber] AS {nameof(LineRow.LotNumber)},
                l.[ManufacturedAt] AS {nameof(LineRow.ManufacturedAt)},
                l.[ExpiresAt] AS {nameof(LineRow.ExpiresAt)},
                l.[UnitCost] AS {nameof(LineRow.UnitCost)}
            FROM [inventory].[PurchaseReceiptLines] AS l
            WHERE l.[ReceiptId] = @ReceiptId;
            """;

        List<LineRow> lineRows = (await connection.QueryAsync<LineRow>(new CommandDefinition(
            lineSql,
            new { request.ReceiptId },
            cancellationToken: cancellationToken))).AsList();

        Guid[] productIds = [.. lineRows.Select(row => row.ProductId).Where(id => id != Guid.Empty).Distinct()];
        Dictionary<Guid, CatalogProductLookupItem> products = productIds.Length == 0
            ? []
            : (await catalog.LookupProductsAsync(productIds, cancellationToken))
                .Where(item => item.Id != Guid.Empty)
                .GroupBy(item => item.Id)
                .ToDictionary(group => group.Key, group => group.First());

        Dictionary<Guid, string> branchNames = [];
        if (header.VendorBranchId != Guid.Empty)
        {
            IReadOnlyList<PricingVendorBranchLookup> branches =
                await pricingApi.LookupVendorBranchesAsync([header.VendorBranchId], cancellationToken);
            PricingVendorBranchLookup? branch = branches.FirstOrDefault(item => item.Id == header.VendorBranchId);
            if (branch is not null)
            {
                branchNames[branch.Id] = branch.Name;
            }
        }

        List<PurchaseReceiptLineResponse> lines =
        [
            .. lineRows.Select(row =>
            {
                products.TryGetValue(row.ProductId, out CatalogProductLookupItem? product);
                return new PurchaseReceiptLineResponse(
                    row.Id,
                    row.ProductId,
                    row.Quantity,
                    row.LotNumber,
                    row.ManufacturedAt.HasValue ? DateOnly.FromDateTime(row.ManufacturedAt.Value) : null,
                    row.ExpiresAt.HasValue ? DateOnly.FromDateTime(row.ExpiresAt.Value) : null,
                    row.UnitCost,
                    new PurchaseReceiptNamedRef(row.ProductId, product?.Name ?? string.Empty));
            }),
        ];

        return new PurchaseReceiptDetailResponse(
            PurchaseReceiptMapping.Map(header, replayed: false, branchNames),
            lines);
    }

    private sealed record LineRow(
        Guid Id,
        Guid ProductId,
        decimal Quantity,
        string LotNumber,
        DateTime? ManufacturedAt,
        DateTime? ExpiresAt,
        decimal UnitCost);
}
