using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Ordering.Application.Orders.Queries.Persistence;

namespace OrderPro.Modules.Ordering.Infrastructure.Orders.Queries;

internal sealed partial class OrdersQueryRepository(IDapperQueryExecutor<OrderingQueryModule> executor) : IOrdersQueryRepository;
