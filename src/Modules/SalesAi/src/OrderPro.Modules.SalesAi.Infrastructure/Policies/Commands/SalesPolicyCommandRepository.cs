using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.SalesAi.Infrastructure.Database;

namespace OrderPro.Modules.SalesAi.Infrastructure.Policies.Commands;

internal sealed class SalesPolicyCommandRepository(CommandRepositoryContext<SalesAiDbContext> context) : GenericCommandRepository<SalesPolicy, Guid, SalesAiDbContext>(context), ISalesPolicyCommandRepository
{
    public async Task<IReadOnlyList<SalesPolicy>> ListPoliciesAsync(CancellationToken cancellationToken) => await LoadOrderedAsync(item => item.Name, cancellationToken);
}
