using OrderPro.Modules.Customers.Application.Customers.Queries.Access;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetStoreAccessGrants;

internal sealed class GetStoreAccessGrantsQueryHandler(IAccessQueryRepository repository)
    : IQueryHandler<GetStoreAccessGrantsQuery, StoreAccessGrantsResponse>
{
    public async Task<Result<StoreAccessGrantsResponse>> Handle(
        GetStoreAccessGrantsQuery request,
        CancellationToken cancellationToken)
    {

        IReadOnlyList<StoreAccessGrantRow> rows = await repository.GetStoreAccessGrantsAsync(request.UserId, cancellationToken);

        StoreAccessGrantCustomerResponse[] customers = rows
            .GroupBy(x => x.CustomerId)
            .Select(group =>
            {
                StoreAccessGrantRow customer = group.First();
                Guid? membershipId = customer.MembershipId is Guid id && id != Guid.Empty ? id : null;
                return new StoreAccessGrantCustomerResponse(
                    membershipId,
                    customer.CustomerId,
                    customer.CustomerName);
            })
            .ToArray();

        StoreAccessGrantStoreResponse[] stores = rows
            .Where(x => x.GrantId != Guid.Empty && x.StoreId != Guid.Empty)
            .DistinctBy(x => x.GrantId)
            .Select(x => new StoreAccessGrantStoreResponse(x.GrantId, x.StoreId, x.StoreName))
            .ToArray();

        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        if (term.Length == 0)
        {
            return new StoreAccessGrantsResponse(customers, stores);
        }

        customers = [.. customers.Where(item =>
            item.CustomerId.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
            || (item.Id?.ToString().Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
            || item.CustomerName.Contains(term, StringComparison.OrdinalIgnoreCase))];
        stores = [.. stores.Where(item =>
            item.Id.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
            || item.StoreId.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
            || item.StoreName.Contains(term, StringComparison.OrdinalIgnoreCase))];
        return new StoreAccessGrantsResponse(customers, stores);
    }
}
