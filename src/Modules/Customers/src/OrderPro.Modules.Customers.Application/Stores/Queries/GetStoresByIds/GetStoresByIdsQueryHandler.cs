using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoresByIds;

internal sealed class GetStoresByIdsQueryHandler(IStoreQueryRepository repository)
    : IQueryHandler<GetStoresByIdsQuery, IReadOnlyList<StoreNameResponse>>
{
    public async Task<Result<IReadOnlyList<StoreNameResponse>>> Handle(
        GetStoresByIdsQuery request,
        CancellationToken cancellationToken)
    {
        Guid[] ids = request.Ids.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (ids.Length == 0)
        {
            return Array.Empty<StoreNameResponse>();
        }

        IReadOnlyList<StoreNameResponse> rows = await repository.GetStoresByIdsAsync(ids, cancellationToken);
        return Result.Success(rows);
    }
}
