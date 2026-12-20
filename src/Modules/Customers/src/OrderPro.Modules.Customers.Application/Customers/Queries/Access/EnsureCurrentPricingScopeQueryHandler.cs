namespace OrderPro.Modules.Customers.Application.Customers.Queries.Access;

internal sealed class EnsureCurrentPricingScopeQueryHandler(IAccessQueryRepository repository, IStoreDelegationScope delegation)
    : IQueryHandler<EnsureCurrentPricingScopeQuery, bool>
{
    public async Task<Result<bool>> Handle(EnsureCurrentPricingScopeQuery request, CancellationToken cancellationToken)
    {
        if (request is { CustomerId: null, StoreId: null })
        {
            return Result.Success(true);
        }

        if (request.CustomerId is not Guid customerId || customerId == Guid.Empty || request.StoreId == Guid.Empty)
        {
            return Result.Failure<bool>(Error.Problem("Customers.InvalidPricingScope", "A valid customer and store scope is required."));
        }

        Result access = await StoreOrderableAccess.CanOrderAsync(
            repository, delegation, request.UserId, customerId, request.StoreId, false, cancellationToken);
        return access.IsSuccess ? Result.Success(true) : Result.Failure<bool>(access.Error);
    }
}
