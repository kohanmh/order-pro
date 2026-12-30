using OrderPro.Modules.Pricing.Application.Vendors.Queries;
using OrderPro.BuildingBlocks.Application.Storage;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.LookupVendorProfiles;

internal sealed class LookupVendorProfilesQueryHandler(
    IVendorQueryRepository repository,
    IStorageProvider storage)
    : IQueryHandler<LookupVendorProfilesQuery, IReadOnlyList<VendorProfileResponse>>
{
    public async Task<Result<IReadOnlyList<VendorProfileResponse>>> Handle(
        LookupVendorProfilesQuery request,
        CancellationToken cancellationToken)
    {
        if (request.VendorIds is null || request.VendorIds.Count == 0)
        {
            return Result.Success<IReadOnlyList<VendorProfileResponse>>([]);
        }

        Guid[] ids = [.. request.VendorIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0)
        {
            return Result.Success<IReadOnlyList<VendorProfileResponse>>([]);
        }

        IReadOnlyList<VendorRow> rows = await repository.LookupVendorProfilesAsync(ids, cancellationToken);

        return Result.Success<IReadOnlyList<VendorProfileResponse>>(
        [
            .. rows.Select(row => new VendorProfileResponse(
                row.Id,
                row.Name,
                string.IsNullOrEmpty(row.ImagePath) ? null : storage.ToPublicPath(row.ImagePath)))
        ]);
    }

    internal sealed record VendorRow(Guid Id, string Name, string? ImagePath);
}
