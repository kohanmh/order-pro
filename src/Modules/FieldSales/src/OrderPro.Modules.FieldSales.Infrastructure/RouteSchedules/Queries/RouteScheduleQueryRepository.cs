using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries.Persistence;

namespace OrderPro.Modules.FieldSales.Infrastructure.RouteSchedules.Queries;

internal sealed partial class RouteScheduleQueryRepository(IDapperQueryExecutor<FieldSalesQueryModule> executor) : IRouteScheduleQueryRepository;
