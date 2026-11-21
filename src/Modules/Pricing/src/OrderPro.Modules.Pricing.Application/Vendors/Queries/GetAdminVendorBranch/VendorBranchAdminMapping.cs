using OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendorBranches;
using OrderPro.Modules.Pricing.Domain.VendorBranches;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendorBranch;

internal sealed record BranchRow(
    Guid Id,
    Guid VendorId,
    string Name,
    string Code,
    string Phone,
    string Address,
    bool IsActive,
    byte[] RowVersion,
    string? VendorName);

internal sealed record RestrictionRow(Guid VendorBranchId, string Kind, Guid MethodId);

internal static class VendorBranchAdminMapping
{
    public static VendorBranchAdminResponse ToResponse(
        BranchRow row,
        IReadOnlyList<RestrictionRow> restrictions,
        IReadOnlyDictionary<Guid, string> paymentNames,
        IReadOnlyDictionary<Guid, string> deliveryNames) =>
        new(
            row.Id,
            new VendorBranchAdminNamedRef(row.VendorId, row.VendorName ?? string.Empty),
            row.Name,
            row.Code,
            NullIfEmpty(row.Phone),
            NullIfEmpty(row.Address),
            row.IsActive,
            Convert.ToBase64String(row.RowVersion),
            Named(Methods(restrictions, row.Id, nameof(BranchMethodKind.Payment)), paymentNames),
            Named(Methods(restrictions, row.Id, nameof(BranchMethodKind.Delivery)), deliveryNames));

    private static Guid[] Methods(IReadOnlyList<RestrictionRow> restrictions, Guid branchId, string kind) =>
        [.. restrictions.Where(x => x.VendorBranchId == branchId && x.Kind == kind).Select(x => x.MethodId)];

    private static VendorBranchAdminMethodResponse[] Named(
        IReadOnlyList<Guid> ids,
        IReadOnlyDictionary<Guid, string> names) =>
        [.. ids.Select(id => new VendorBranchAdminMethodResponse(id, names.GetValueOrDefault(id, string.Empty)))];

    private static string? NullIfEmpty(string? value) =>
        string.IsNullOrEmpty(value) ? null : value;
}
