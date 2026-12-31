using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Ordering.Application.Proofs.Queries.Persistence;

namespace OrderPro.Modules.Ordering.Infrastructure.Proofs.Queries;

internal sealed partial class ProofsQueryRepository(IDapperQueryExecutor<OrderingQueryModule> executor) : IProofsQueryRepository;
