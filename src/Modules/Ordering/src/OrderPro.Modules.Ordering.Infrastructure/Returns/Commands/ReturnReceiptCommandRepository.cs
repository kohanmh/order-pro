using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Ordering.Domain.ReturnReceipts;
using OrderPro.Modules.Ordering.Domain.ReturnReceipts.ReturnReceiptLines;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Returns;

internal sealed class ReturnReceiptCommandRepository(CommandRepositoryContext<OrderingDbContext> context) : GenericCommandRepository<ReturnReceipt, Guid, OrderingDbContext>(context), IReturnReceiptCommandRepository
{
    public override Task<ReturnReceipt?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<ReturnReceipt>(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<ReturnReceipt>> ListAsync(
        Guid? returnRequestId,
        CancellationToken cancellationToken = default)
    {
        return await LoadRelatedOrderedAsync<ReturnReceipt, DateTime>(x => !returnRequestId.HasValue || x.ReturnRequestId == returnRequestId, x => x.ReceivedAtUtc, true, false, cancellationToken);
    }

    public async Task<IReadOnlyList<ReturnReceiptLine>> ListLinesAsync(
        Guid receiptId,
        CancellationToken cancellationToken = default) =>
        await LoadRelatedAsync<ReturnReceiptLine>(x => x.ReturnReceiptId == receiptId, cancellationToken);

    public void InsertLine(ReturnReceiptLine line) => AddRelated(line);
}
