using OrderPro.Modules.Ordering.Domain.ReturnReceipts;
using OrderPro.Modules.Ordering.Domain.ReturnReceipts.ReturnReceiptLines;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Returns;

internal sealed class ReturnReceiptRepository(OrderingDbContext context) : IReturnReceiptRepository
{
    public Task<ReturnReceipt?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.ReturnReceipts.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<ReturnReceipt>> ListAsync(
        Guid? returnRequestId,
        CancellationToken cancellationToken = default)
    {
        IQueryable<ReturnReceipt> query = context.ReturnReceipts.AsNoTracking();
        if (returnRequestId.HasValue)
        {
            query = query.Where(x => x.ReturnRequestId == returnRequestId.Value);
        }

        return await query.OrderByDescending(x => x.ReceivedAtUtc).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ReturnReceiptLine>> ListLinesAsync(
        Guid receiptId,
        CancellationToken cancellationToken = default) =>
        await context.ReturnReceiptLines.Where(x => x.ReturnReceiptId == receiptId).ToListAsync(cancellationToken);

    public void Insert(ReturnReceipt receipt) => context.ReturnReceipts.Add(receipt);

    public void InsertLine(ReturnReceiptLine line) => context.ReturnReceiptLines.Add(line);
}
