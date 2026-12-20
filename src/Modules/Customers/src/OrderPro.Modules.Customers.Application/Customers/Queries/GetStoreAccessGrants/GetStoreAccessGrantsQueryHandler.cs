using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Queries.Access;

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

        return new StoreAccessGrantsResponse(customers, stores);
    }
}
