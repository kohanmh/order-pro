using OrderPro.BuildingBlocks.Application.Authentication;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.Access;

internal interface IStoreDelegationScope
{
    Task<Result<VisitorStoreSession?>> GetAsync(CancellationToken cancellationToken);
}
