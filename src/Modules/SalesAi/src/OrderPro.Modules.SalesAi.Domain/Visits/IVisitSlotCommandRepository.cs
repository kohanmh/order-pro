using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.SalesAi.Domain.Visits;

public interface IVisitSlotCommandRepository : IGenericCommandRepository<VisitSlot, Guid>
{
}
