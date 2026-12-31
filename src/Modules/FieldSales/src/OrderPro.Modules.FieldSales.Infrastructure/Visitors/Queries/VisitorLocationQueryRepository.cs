using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries.Persistence;

namespace OrderPro.Modules.FieldSales.Infrastructure.Visitors.Queries;

internal sealed partial class VisitorLocationQueryRepository(IDapperQueryExecutor<FieldSalesQueryModule> executor) : IVisitorLocationQueryRepository;
