using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Domain.Documents;

public sealed class StockTransfer : AggregateRoot
{
    private readonly List<StockTransferLine> _lines = [];

    private StockTransfer()
    {
    }

    private StockTransfer(
        Guid id,
        string transferNumber,
        Guid sourceWarehouseId,
        Guid destinationWarehouseId,
        Guid createdBy,
        DateTime createdAtUtc)
        : base(id)
    {
        TransferNumber = transferNumber;
        SourceWarehouseId = sourceWarehouseId;
        DestinationWarehouseId = destinationWarehouseId;
        CreatedBy = createdBy;
        CreatedAtUtc = createdAtUtc;
    }

    public string TransferNumber { get; private set; } = string.Empty;
    public Guid SourceWarehouseId { get; private set; }
    public Guid DestinationWarehouseId { get; private set; }
    public TransferStatus Status { get; private set; }
    public DateTime? DispatchedAtUtc { get; private set; }
    public DateTime? ReceivedAtUtc { get; private set; }
    public Guid CreatedBy { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public Warehouse SourceWarehouse { get; private set; } = null!;
    public Warehouse DestinationWarehouse { get; private set; } = null!;
    public IReadOnlyCollection<StockTransferLine> Lines => _lines.AsReadOnly();

    public static Result<StockTransfer> Create(
        string number,
        Guid sourceWarehouseId,
        Guid destinationWarehouseId,
        Guid creator,
        DateTime now)
    {
        if (sourceWarehouseId == Guid.Empty || destinationWarehouseId == Guid.Empty || creator == Guid.Empty)
        {
            return Result.Failure<StockTransfer>(InventoryDocumentErrors.IdentifiersRequired);
        }

        if (sourceWarehouseId == destinationWarehouseId)
        {
            return Result.Failure<StockTransfer>(InventoryDocumentErrors.WarehousesMustDiffer);
        }

        Result<string> transferNumber = PurchaseReceipt.DocumentNumber(number);
        if (transferNumber.IsFailure)
        {
            return Result.Failure<StockTransfer>(transferNumber.Error);
        }

        return new StockTransfer(
            Guid.NewGuid(),
            transferNumber.Value,
            sourceWarehouseId,
            destinationWarehouseId,
            creator,
            now);
    }

    public Result Dispatch(DateTime now)
    {
        if (Status == TransferStatus.InTransit)
        {
            return Result.Success();
        }

        if (Status != TransferStatus.Draft)
        {
            return Result.Failure(InventoryDocumentErrors.TransferNotDraft);
        }

        Status = TransferStatus.InTransit;
        DispatchedAtUtc = now;
        return Result.Success();
    }

    public Result Receive(DateTime now)
    {
        if (Status == TransferStatus.Received)
        {
            return Result.Success();
        }

        if (Status != TransferStatus.InTransit)
        {
            return Result.Failure(InventoryDocumentErrors.TransferNotInTransit);
        }

        Status = TransferStatus.Received;
        ReceivedAtUtc = now;
        return Result.Success();
    }

    public Result Cancel()
    {
        if (Status != TransferStatus.Draft)
        {
            return Result.Failure(InventoryDocumentErrors.OnlyDraftCanCancel);
        }

        Status = TransferStatus.Cancelled;
        return Result.Success();
    }

    public Result AddLine(Guid productId, Guid? lotId, decimal quantity)
    {
        if (Status != TransferStatus.Draft)
        {
            return Result.Failure(InventoryDocumentErrors.TransferNotDraft);
        }

        if (productId == Guid.Empty)
        {
            return Result.Failure(InventoryDocumentErrors.IdentifiersRequired);
        }

        Result<StockTransferLine> line = StockTransferLine.Create(Id, productId, lotId, quantity);
        if (line.IsFailure)
        {
            return Result.Failure(line.Error);
        }

        _lines.Add(line.Value);
        return Result.Success();
    }
}
