using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.FieldSales.Domain.SalesLines;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Verification;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using OrderPro.Modules.FieldSales.Infrastructure.Database;

namespace OrderPro.Modules.FieldSales.Infrastructure.FieldSales;

internal sealed class VisitorLocationCommandRepository(CommandRepositoryContext<FieldSalesDbContext> context) : GenericCommandRepository<VisitorLocation, Guid, FieldSalesDbContext>(context), IVisitorLocationCommandRepository
{
}
