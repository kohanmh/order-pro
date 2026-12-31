using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Ordering.Application.VendorOrders.Queries.Persistence;

namespace OrderPro.Modules.Ordering.Infrastructure.VendorOrders.Queries;

internal sealed partial class VendorOrdersQueryRepository(IDapperQueryExecutor<OrderingQueryModule> executor) : IVendorOrdersQueryRepository;
