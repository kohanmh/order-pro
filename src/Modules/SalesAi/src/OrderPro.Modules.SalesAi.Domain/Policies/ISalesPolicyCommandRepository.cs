using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.SalesAi.Domain.Policies;

public interface ISalesPolicyCommandRepository : IGenericCommandRepository<SalesPolicy, Guid>
{
    Task<IReadOnlyList<SalesPolicy>> ListPoliciesAsync(CancellationToken cancellationToken);
}
