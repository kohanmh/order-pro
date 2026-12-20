using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreOptions;

internal sealed class GetStoreOptionsQueryHandler(IStoreQueryRepository repository)
    : IQueryHandler<GetStoreOptionsQuery, IReadOnlyList<StoreOptionResponse>>
{
    public async Task<Result<IReadOnlyList<StoreOptionResponse>>> Handle(
        GetStoreOptionsQuery request,
        CancellationToken cancellationToken)
    {

        IReadOnlyList<StoreOptionResponse> items = await repository.GetStoreOptionsAsync(cancellationToken);
        return Result.Success(items);
    }
}
