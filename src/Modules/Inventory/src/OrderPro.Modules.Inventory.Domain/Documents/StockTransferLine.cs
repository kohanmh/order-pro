using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Domain.Lots;

namespace OrderPro.Modules.Inventory.Domain.Documents;

public sealed class StockTransferLine : Entity
{
    private StockTransferLine()
    {
    }

    private StockTransferLine(Guid id, Guid transferId, Guid productId, Guid? lotId, decimal quantity)
        : base(id)
    {
        TransferId = transferId;
        ProductId = productId;
        LotId = lotId;
        Quantity = quantity;
    }

    public Guid TransferId { get; private set; }
    public Guid ProductId { get; private set; }
    public Guid? LotId { get; private set; }
    public decimal Quantity { get; private set; }

    public StockTransfer Transfer { get; private set; } = null!;
    public InventoryLot? Lot { get; private set; }

    internal static Result<StockTransferLine> Create(Guid transferId, Guid productId, Guid? lotId, decimal quantity)
    {
        Result<decimal> amount = InventoryQuantity.Positive(quantity, InventoryDocumentErrors.InvalidQuantity);
        if (amount.IsFailure)
        {
            return Result.Failure<StockTransferLine>(amount.Error);
        }

        return new StockTransferLine(Guid.NewGuid(), transferId, productId, lotId, amount.Value);
    }
}
