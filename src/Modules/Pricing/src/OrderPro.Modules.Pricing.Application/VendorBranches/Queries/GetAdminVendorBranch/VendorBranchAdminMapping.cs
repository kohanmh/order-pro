
using OrderPro.Modules.Pricing.Domain.VendorBranches;
namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetAdminVendorBranch;

internal sealed record BranchRow(
    Guid Id,
    Guid VendorId,
    string Name,
    string Code,
    string? Phone,
    string? Address,
    bool IsActive,
    byte[]? RowVersion,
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
            new VendorRef(row.VendorId, row.VendorName ?? string.Empty),
            row.Name,
            row.Code,
            NullIfEmpty(row.Phone),
            NullIfEmpty(row.Address),
            row.IsActive,
            row.RowVersion is { Length: > 0 } version ? Convert.ToBase64String(version) : string.Empty,
            Named(Methods(restrictions, row.Id, nameof(BranchMethodKind.Payment)), paymentNames),
            Named(Methods(restrictions, row.Id, nameof(BranchMethodKind.Delivery)), deliveryNames));

    private static Guid[] Methods(IReadOnlyList<RestrictionRow> restrictions, Guid branchId, string kind) =>
        [.. restrictions.Where(x => x.VendorBranchId == branchId && x.Kind == kind).Select(x => x.MethodId)];

    private static VendorBranchAdminMethodResponse[] Named(
        IReadOnlyList<Guid> ids,
        IReadOnlyDictionary<Guid, string> names) =>
        [.. ids.Select(id => new VendorBranchAdminMethodResponse(id, names.GetValueOrDefault(id, string.Empty)))];

    private static string? NullIfEmpty(string? value) => string.IsNullOrEmpty(value) ? null : value;
}
