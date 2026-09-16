namespace OrderPro.Modules.Inventory.Domain.Documents;

public interface IStockTransferRepository
{
    Task<StockTransfer?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<StockTransfer?> GetWithLinesAsync(Guid id, CancellationToken cancellationToken = default);
    void Insert(StockTransfer transfer);
    void InsertLine(StockTransferLine line);
    void SetOriginalRowVersion(StockTransfer transfer, byte[] rowVersion);
}
