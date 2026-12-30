using OrderPro.Modules.Pricing.Application.Vendors.Queries;
using OrderPro.Modules.Pricing.Domain.Vendors;
using OrderPro.BuildingBlocks.Application.Storage;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendor;

internal sealed class GetAdminVendorQueryHandler(
    IVendorQueryRepository repository,
    IStorageProvider storage)
    : IQueryHandler<GetAdminVendorQuery, VendorAdminDetailResponse>
{
    public async Task<Result<VendorAdminDetailResponse>> Handle(
        GetAdminVendorQuery request,
        CancellationToken cancellationToken)
    {
        VendorDetailRow? row = await repository.GetAdminVendorAsync(request.Id, cancellationToken);

        if (row is null)
        {
            return Result.Failure<VendorAdminDetailResponse>(VendorErrors.NotFound(request.Id));
        }

        return new VendorAdminDetailResponse(
            row.Id,
            row.Name,
            row.Code,
            string.IsNullOrEmpty(row.Phone) ? null : row.Phone,
            string.IsNullOrEmpty(row.Address) ? null : row.Address,
            string.IsNullOrEmpty(row.EconomicCode) ? null : row.EconomicCode,
            string.IsNullOrEmpty(row.ImagePath) ? null : storage.ToPublicPath(row.ImagePath),
            row.IsActive,
            row.CreatedAtUtc,
            Convert.ToBase64String(row.RowVersion));
    }

    internal sealed record VendorDetailRow(
        Guid Id,
        string Name,
        string Code,
        string Phone,
        string Address,
        string EconomicCode,
        string ImagePath,
        bool IsActive,
        DateTime CreatedAtUtc,
        byte[] RowVersion);
}
