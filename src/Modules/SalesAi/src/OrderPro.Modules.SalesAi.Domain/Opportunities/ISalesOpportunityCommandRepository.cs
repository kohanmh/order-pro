using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.SalesAi.Domain.Opportunities;

public interface ISalesOpportunityCommandRepository : IGenericCommandRepository<SalesOpportunity, Guid>
{
    Task<IReadOnlyList<SalesOpportunity>> ListOpenOpportunitiesAsync(Guid customerId, CancellationToken cancellationToken);
}
