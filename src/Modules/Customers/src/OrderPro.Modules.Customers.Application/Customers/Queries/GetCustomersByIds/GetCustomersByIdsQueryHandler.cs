using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomersByIds;

internal sealed class GetCustomersByIdsQueryHandler(ICustomerQueryRepository repository)
    : IQueryHandler<GetCustomersByIdsQuery, IReadOnlyList<CustomerNameResponse>>
{
    public async Task<Result<IReadOnlyList<CustomerNameResponse>>> Handle(
        GetCustomersByIdsQuery request,
        CancellationToken cancellationToken)
    {
        Guid[] ids = request.Ids.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (ids.Length == 0)
        {
            return Array.Empty<CustomerNameResponse>();
        }

        IReadOnlyList<CustomerNameResponse> rows = await repository.GetCustomersByIdsAsync(ids, cancellationToken);
        return Result.Success(rows);
    }
}
