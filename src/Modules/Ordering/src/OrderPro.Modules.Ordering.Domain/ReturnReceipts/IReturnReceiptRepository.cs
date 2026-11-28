using OrderPro.Modules.Ordering.Domain.ReturnReceipts.ReturnReceiptLines;

namespace OrderPro.Modules.Ordering.Domain.ReturnReceipts;

public interface IReturnReceiptRepository
{
    Task<ReturnReceipt?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ReturnReceipt>> ListAsync(
        Guid? returnRequestId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ReturnReceiptLine>> ListLinesAsync(
        Guid receiptId,
        CancellationToken cancellationToken = default);

    void Insert(ReturnReceipt receipt);

    void InsertLine(ReturnReceiptLine line);
}
