using OrderPro.Modules.Customers.Application.Customers.Queries.Access;
using OrderPro.Modules.Customers.Domain.Stores;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetIntelligenceStores;

internal sealed class GetIntelligenceStoresQueryHandler(IStoreQueryRepository repository, ICustomerSearchScope authorization)
    : IQueryHandler<GetIntelligenceStoresQuery, IReadOnlyList<IntelligenceStoreResponse>>
{
    public async Task<Result<IReadOnlyList<IntelligenceStoreResponse>>> Handle(
        GetIntelligenceStoresQuery request,
        CancellationToken cancellationToken)
    {
        Result access = await authorization.RequireDirectoryReadAsync(request.CallerId, cancellationToken);
        if (access.IsFailure)
        {
            return Result.Failure<IReadOnlyList<IntelligenceStoreResponse>>(access.Error);
        }

        IReadOnlyList<IntelligenceStoreResponse> items = await repository.GetIntelligenceStoresAsync(request.CustomerId, cancellationToken);

        return Result.Success(items);
    }
}

internal sealed class GetIntelligenceStoreQueryHandler(IStoreQueryRepository repository, ICustomerSearchScope authorization)
    : IQueryHandler<GetIntelligenceStoreQuery, IntelligenceStoreResponse>
{
    public async Task<Result<IntelligenceStoreResponse>> Handle(
        GetIntelligenceStoreQuery request,
        CancellationToken cancellationToken)
    {
        Result access = await authorization.RequireDirectoryReadAsync(request.CallerId, cancellationToken);
        if (access.IsFailure)
        {
            return Result.Failure<IntelligenceStoreResponse>(access.Error);
        }

        IntelligenceStoreResponse? item =
            await repository.GetIntelligenceStoreAsync(request.StoreId, cancellationToken);

        return item is null
            ? Result.Failure<IntelligenceStoreResponse>(StoreErrors.NotFound(request.StoreId))
            : item;
    }
}
