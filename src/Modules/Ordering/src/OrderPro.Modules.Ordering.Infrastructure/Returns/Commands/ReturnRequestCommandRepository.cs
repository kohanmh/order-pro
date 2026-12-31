using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Ordering.Domain.ReturnRequests;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Returns;

internal sealed class ReturnRequestCommandRepository(CommandRepositoryContext<OrderingDbContext> context) : GenericCommandRepository<ReturnRequest, Guid, OrderingDbContext>(context), IReturnRequestCommandRepository
{
    public override Task<ReturnRequest?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        LoadWithAsync(x => x.Id == id, x => x.Lines, cancellationToken);

}
