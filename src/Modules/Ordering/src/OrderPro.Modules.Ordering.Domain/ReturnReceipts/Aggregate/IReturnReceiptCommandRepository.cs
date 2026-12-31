using OrderPro.Modules.Ordering.Domain.ReturnReceipts.ReturnReceiptLines;

namespace OrderPro.Modules.Ordering.Domain.ReturnReceipts;

public interface IReturnReceiptCommandRepository : IGenericCommandRepository<ReturnReceipt, Guid>
{
    Task<IReadOnlyList<ReturnReceipt>> ListAsync(
        Guid? returnRequestId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ReturnReceiptLine>> ListLinesAsync(
        Guid receiptId,
        CancellationToken cancellationToken = default);

    void InsertLine(ReturnReceiptLine line);
}
