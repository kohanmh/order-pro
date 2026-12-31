using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.FieldSales.Application.SalesLines.Queries.Persistence;

namespace OrderPro.Modules.FieldSales.Infrastructure.SalesLines.Queries;

internal sealed partial class SalesLineQueryRepository(IDapperQueryExecutor<FieldSalesQueryModule> executor) : ISalesLineQueryRepository;
