using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Domain.SalesRoutes;

public interface IVisitActivityCommandRepository : IGenericCommandRepository<VisitActivity, Guid>
{
}
