namespace OrderPro.Modules.Inventory.Domain.Transfers;

public interface IStockTransferCommandRepository : IGenericCommandRepository<StockTransfer, Guid>
{
    Task<StockTransfer?> GetWithLinesAsync(Guid id, CancellationToken cancellationToken = default);
    void SetOriginalRowVersion(StockTransfer transfer, byte[] rowVersion);
}
