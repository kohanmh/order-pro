using OrderPro.Modules.Pricing.Application.VendorBranches.Queries;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetAdminVendorBranches;

internal sealed class GetAdminVendorBranchesQueryHandler(IVendorBranchQueryRepository repository)
    : IQueryHandler<GetAdminVendorBranchesQuery, PaginatedResult<VendorBranchItemResponse>>
{
    public async Task<Result<PaginatedResult<VendorBranchItemResponse>>> Handle(
        GetAdminVendorBranchesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string searchTerm) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        var parameters = new Parameters(
            Search: searchTerm,
            VendorId: request.VendorId is Guid id && id != Guid.Empty ? id : null,
            IsActive: request.IsActive,
            Take: pageSize,
            Skip: (page - 1) * pageSize);

        (IReadOnlyList<VendorBranchListRow> rows, int totalCount) = await repository.GetAdminVendorBranchesAsync(parameters, cancellationToken);

        List<VendorBranchItemResponse> items = [.. rows.Select(row => row.ToItemResponse())];
        return new PaginatedResult<VendorBranchItemResponse>(items, page, pageSize, totalCount);
    }

    internal sealed record Parameters(
        string Search,
        Guid? VendorId,
        bool? IsActive,
        int Take,
        int Skip);
}

internal sealed class VendorBranchListRow
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Code { get; init; } = string.Empty;
    public bool IsActive { get; init; }
    public byte[] RowVersion { get; init; } = [];
    public VendorJoin? Vendor { get; set; }
}

internal sealed class VendorJoin
{
    public Guid VendorId { get; init; }
    public string? VendorName { get; init; }
}

file static class VendorBranchListRowMapping
{
    public static VendorBranchItemResponse ToItemResponse(this VendorBranchListRow row) =>
        new(
            row.Id,
            row.Vendor is { VendorId: var vendorId } && vendorId != Guid.Empty
                ? new VendorRef(vendorId, row.Vendor.VendorName ?? string.Empty)
                : new VendorRef(Guid.Empty, string.Empty),
            row.Name,
            row.Code,
            row.IsActive,
            row.RowVersion is { Length: > 0 } ? Convert.ToBase64String(row.RowVersion) : string.Empty);
}
