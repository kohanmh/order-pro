using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.SalesAi.Infrastructure.Database;

namespace OrderPro.Modules.SalesAi.Infrastructure.Opportunities.Commands;

internal sealed class SalesOpportunityCommandRepository(CommandRepositoryContext<SalesAiDbContext> context) : GenericCommandRepository<SalesOpportunity, Guid, SalesAiDbContext>(context), ISalesOpportunityCommandRepository
{
    public async Task<IReadOnlyList<SalesOpportunity>> ListOpenOpportunitiesAsync(Guid customerId, CancellationToken cancellationToken) => await LoadAsync(item => item.CustomerId == customerId && item.Status == OpportunityStatus.Open, cancellationToken);
}
