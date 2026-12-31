using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.FieldSales.Application.Visits.Queries.Persistence;

namespace OrderPro.Modules.FieldSales.Infrastructure.Visits.Queries;

internal sealed partial class VisitQueryRepository(IDapperQueryExecutor<FieldSalesQueryModule> executor) : IVisitQueryRepository;
