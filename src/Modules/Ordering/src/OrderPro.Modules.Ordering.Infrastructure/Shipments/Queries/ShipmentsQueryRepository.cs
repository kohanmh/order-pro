using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Ordering.Application.Shipments.Queries.Persistence;

namespace OrderPro.Modules.Ordering.Infrastructure.Shipments.Queries;

internal sealed partial class ShipmentsQueryRepository(IDapperQueryExecutor<OrderingQueryModule> executor) : IShipmentsQueryRepository;
