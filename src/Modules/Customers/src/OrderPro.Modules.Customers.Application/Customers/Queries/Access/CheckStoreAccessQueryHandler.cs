namespace OrderPro.Modules.Customers.Application.Customers.Queries.Access;

internal sealed class CheckStoreAccessQueryHandler(IAccessQueryRepository repository, IStoreDelegationScope delegation)
    : IQueryHandler<CheckStoreAccessQuery, bool>
{
    public async Task<Result<bool>> Handle(CheckStoreAccessQuery request, CancellationToken cancellationToken)
    {
        Result access = await StoreOrderableAccess.CanOrderAsync(
            repository, delegation, request.UserId, request.CustomerId, request.StoreId, false, cancellationToken);
        return access.IsFailure ? Result.Failure<bool>(access.Error) : Result.Success(true);
    }
}
