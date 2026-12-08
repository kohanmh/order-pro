using OrderPro.Modules.Inventory.Application.Warehouses.Queries.GetWarehouses;
using OrderPro.Modules.Inventory.Domain.Warehouses;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Inventory.Application.Warehouses.Queries.GetWarehouse;

internal sealed class GetWarehouseQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IPricingApi pricingApi)
    : IQueryHandler<GetWarehouseQuery, WarehouseResponse>
{
    public async Task<Result<WarehouseResponse>> Handle(
        GetWarehouseQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        string sql =
            $"""
            SELECT
                w.Id AS {nameof(WarehouseDetailRow.Id)},
                w.Name AS {nameof(WarehouseDetailRow.Name)},
                w.Code AS {nameof(WarehouseDetailRow.Code)},
                w.IsActive AS {nameof(WarehouseDetailRow.IsActive)},
                CASE
                    WHEN w.VendorBranchId IS NULL
                        OR w.VendorBranchId = CONVERT(uniqueidentifier, '00000000-0000-0000-0000-000000000000')
                    THEN NULL
                    ELSE w.VendorBranchId
                END AS {nameof(WarehouseDetailRow.VendorBranchId)}
            FROM [inventory].Warehouses AS w
            WHERE w.Id = @WarehouseId;
            """;

        WarehouseDetailRow? row = await connection.QuerySingleOrDefaultAsync<WarehouseDetailRow>(
            new CommandDefinition(sql, new { request.WarehouseId }, cancellationToken: cancellationToken));

        if (row is null)
        {
            return Result.Failure<WarehouseResponse>(WarehouseErrors.NotFound(request.WarehouseId));
        }

        return await MapAsync(row, cancellationToken);
    }

    private async Task<WarehouseResponse> MapAsync(
        WarehouseDetailRow row,
        CancellationToken cancellationToken)
    {
        Guid? branchId = row.VendorBranchId is Guid value && value != Guid.Empty ? value : null;
        if (branchId is not Guid resolved)
        {
            return new WarehouseResponse(row.Id, row.Name, row.Code, row.IsActive);
        }

        IReadOnlyList<PricingVendorBranchLookup> lookups =
            await pricingApi.LookupVendorBranchesAsync([resolved], cancellationToken);
        PricingVendorBranchLookup? lookup = lookups.FirstOrDefault(item => item.Id == resolved);

        WarehouseNamedRef vendorBranch = new(resolved, lookup?.Name ?? string.Empty);
        WarehouseNamedRef? vendor = lookup is not null && lookup.VendorId != Guid.Empty
            ? new WarehouseNamedRef(lookup.VendorId, lookup.VendorName)
            : null;

        return new WarehouseResponse(row.Id, row.Name, row.Code, row.IsActive, vendorBranch, vendor);
    }

    private sealed record WarehouseDetailRow(
        Guid Id,
        string Name,
        string Code,
        bool IsActive,
        Guid? VendorBranchId);
}
