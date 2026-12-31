using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Ordering.Application.Intelligence.Queries.Persistence;

namespace OrderPro.Modules.Ordering.Infrastructure.Intelligence.Queries;

internal sealed partial class IntelligenceQueryRepository(IDapperQueryExecutor<OrderingQueryModule> executor) : IIntelligenceQueryRepository;
