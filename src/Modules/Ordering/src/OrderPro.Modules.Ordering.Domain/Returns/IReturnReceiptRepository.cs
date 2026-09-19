namespace OrderPro.Modules.Ordering.Domain.Returns;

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
