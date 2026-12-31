using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.FieldSales.Application.RouteStores.Queries.Persistence;

namespace OrderPro.Modules.FieldSales.Infrastructure.RouteStores.Queries;

internal sealed partial class RouteStoreQueryRepository(IDapperQueryExecutor<FieldSalesQueryModule> executor) : IRouteStoreQueryRepository;
