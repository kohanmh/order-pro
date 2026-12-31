using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Ordering.Application.Returns.Queries.Persistence;

namespace OrderPro.Modules.Ordering.Infrastructure.Returns.Queries;

internal sealed partial class ReturnsQueryRepository(IDapperQueryExecutor<OrderingQueryModule> executor) : IReturnsQueryRepository;
