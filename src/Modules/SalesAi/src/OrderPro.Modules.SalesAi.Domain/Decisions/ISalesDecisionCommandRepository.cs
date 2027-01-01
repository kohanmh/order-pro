using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.SalesAi.Domain.Decisions;

public interface ISalesDecisionCommandRepository : IGenericCommandRepository<SalesDecision, Guid>
{
}
