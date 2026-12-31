using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.Persistence;

namespace OrderPro.Modules.FieldSales.Infrastructure.SalesRoutes.Queries;

internal sealed partial class SalesRouteQueryRepository(IDapperQueryExecutor<FieldSalesQueryModule> executor) : ISalesRouteQueryRepository;
