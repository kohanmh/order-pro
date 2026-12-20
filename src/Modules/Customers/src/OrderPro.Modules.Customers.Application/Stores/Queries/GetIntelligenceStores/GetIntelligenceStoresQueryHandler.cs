using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetIntelligenceStores;

internal sealed class GetIntelligenceStoresQueryHandler(IStoreQueryRepository repository)
    : IQueryHandler<GetIntelligenceStoresQuery, IReadOnlyList<IntelligenceStoreResponse>>
{
    public async Task<Result<IReadOnlyList<IntelligenceStoreResponse>>> Handle(
        GetIntelligenceStoresQuery request,
        CancellationToken cancellationToken)
    {

        IReadOnlyList<IntelligenceStoreResponse> items = await repository.GetIntelligenceStoresAsync(request.CustomerId, cancellationToken);

        return Result.Success(items);
    }
}

internal sealed class GetIntelligenceStoreQueryHandler(IStoreQueryRepository repository)
    : IQueryHandler<GetIntelligenceStoreQuery, IntelligenceStoreResponse>
{
    public async Task<Result<IntelligenceStoreResponse>> Handle(
        GetIntelligenceStoreQuery request,
        CancellationToken cancellationToken)
    {

        IntelligenceStoreResponse? item =
            await repository.GetIntelligenceStoreAsync(request.StoreId, cancellationToken);

        return item is null
            ? Result.Failure<IntelligenceStoreResponse>(StoreErrors.NotFound(request.StoreId))
            : item;
    }
}
