using OrderPro.Modules.Pricing.Application.Vendors.Queries;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetActiveVendorIds;

internal sealed class GetActiveVendorIdsQueryHandler(IVendorQueryRepository repository)
    : IQueryHandler<GetActiveVendorIdsQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(
        GetActiveVendorIdsQuery request,
        CancellationToken cancellationToken)
    {
        Guid[] ids = [.. request.VendorIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        IReadOnlyList<Guid> active = await repository.GetActiveVendorIdsAsync(ids, cancellationToken);

        return Result.Success<IReadOnlyList<Guid>>([.. active]);
    }
}
