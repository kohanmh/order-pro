using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Domain.Visitors;

public interface IVisitorLocationCommandRepository : IGenericCommandRepository<VisitorLocation, Guid>
{
}
