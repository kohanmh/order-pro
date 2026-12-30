using OrderPro.Modules.Pricing.Application.Vendors.Queries;
using OrderPro.BuildingBlocks.Application.Storage;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.ListActiveVendors;

internal sealed class ListActiveVendorsQueryHandler(
    IVendorQueryRepository repository,
    IStorageProvider storage)
    : IQueryHandler<ListActiveVendorsQuery, IReadOnlyList<ActiveVendorResponse>>
{
    public async Task<Result<IReadOnlyList<ActiveVendorResponse>>> Handle(
        ListActiveVendorsQuery request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<VendorRow> rows = await repository.ListActiveVendorsAsync(cancellationToken);

        ActiveVendorResponse[] items =
        [
            .. rows.Select(row => new ActiveVendorResponse(
                row.Id,
                row.Name,
                string.IsNullOrEmpty(row.ImagePath) ? null : storage.ToPublicPath(row.ImagePath)))
        ];

        return items;
    }

    internal sealed record VendorRow(Guid Id, string Name, string? ImagePath);
}
