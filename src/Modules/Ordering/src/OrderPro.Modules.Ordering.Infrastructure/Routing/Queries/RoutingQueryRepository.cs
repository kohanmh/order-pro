using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Ordering.Application.Routing.Queries.Persistence;

namespace OrderPro.Modules.Ordering.Infrastructure.Routing.Queries;

internal sealed partial class RoutingQueryRepository(IDapperQueryExecutor<OrderingQueryModule> executor) : IRoutingQueryRepository;
