using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Ordering.Application.Deliveries.Queries.Persistence;

namespace OrderPro.Modules.Ordering.Infrastructure.Deliveries.Queries;

internal sealed partial class DeliveriesQueryRepository(IDapperQueryExecutor<OrderingQueryModule> executor) : IDeliveriesQueryRepository;
