using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.FieldSales.Application.Schedules.Queries.Persistence;

namespace OrderPro.Modules.FieldSales.Infrastructure.Schedules.Queries;

internal sealed partial class ScheduleQueryRepository(IDapperQueryExecutor<FieldSalesQueryModule> executor) : IScheduleQueryRepository;
