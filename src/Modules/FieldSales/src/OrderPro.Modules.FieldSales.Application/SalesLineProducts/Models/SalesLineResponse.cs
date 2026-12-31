using OrderPro.Modules.FieldSales.Domain.SalesLines;

namespace OrderPro.Modules.FieldSales.Application.SalesLineProducts.Moldes;

public sealed record ReplaceSalesLineProductsResponse(Guid SalesLineId, int ProductCount);
public sealed record SalesLineResponse(
    Guid Id,
    string Name,
    string Code,
    Guid? VendorBranchId,
    decimal? OutSourceId,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    string RowVersion);

internal static class SalesLineMapper
{
    internal static SalesLineResponse Map(SalesLine line) =>
        new(
            line.Id,
            line.Name,
            line.Code,
            line.VendorBranchId,
            line.OutSourceId,
            line.IsActive,
            line.CreatedAtUtc,
            line.UpdatedAtUtc,
            Convert.ToBase64String(line.RowVersion ?? []));

    internal static SalesLineResponse Map(SalesLineRow row) =>
        new(
            row.Id,
            row.Name,
            row.Code,
            row.VendorBranchId,
            row.OutSourceId,
            row.IsActive,
            row.CreatedAtUtc,
            row.UpdatedAtUtc,
            Convert.ToBase64String(row.RowVersion ?? []));

    internal sealed record SalesLineRow(
        Guid Id,
        string Name,
        string Code,
        Guid? VendorBranchId,
        decimal? OutSourceId,
        bool IsActive,
        DateTime CreatedAtUtc,
        DateTime UpdatedAtUtc,
        byte[] RowVersion);
}
