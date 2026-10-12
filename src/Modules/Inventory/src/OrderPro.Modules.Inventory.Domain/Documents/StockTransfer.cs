using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Domain.Documents;

public enum TransferStatus
{
    Draft,
    InTransit,
    Received,
    Cancelled
}

public sealed class StockTransfer : Entity
{
    private readonly List<StockTransferLine> _lines = [];

    private StockTransfer()
    {
    }

    public Guid Id { get; private set; }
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

        return new StockTransfer
        {
            Id = Guid.NewGuid(),
            TransferNumber = transferNumber.Value,
            SourceWarehouseId = sourceWarehouseId,
            DestinationWarehouseId = destinationWarehouseId,
            CreatedBy = creator,
            CreatedAtUtc = now
        };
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
}

public sealed class StockTransferLine : Entity
{
    private StockTransferLine()
    {
    }

    public Guid Id { get; private set; }
    public Guid TransferId { get; private set; }
    public Guid ProductId { get; private set; }
    public Guid? LotId { get; private set; }
    public decimal Quantity { get; private set; }

    public StockTransfer Transfer { get; private set; } = null!;
    public InventoryLot? Lot { get; private set; }

    public static Result<StockTransferLine> Create(Guid transferId, Guid productId, Guid? lotId, decimal quantity)
    {
        Result<decimal> amount = InventoryQuantity.Positive(quantity, InventoryDocumentErrors.InvalidQuantity);
        if (amount.IsFailure)
        {
            return Result.Failure<StockTransferLine>(amount.Error);
        }

        return new StockTransferLine
        {
            Id = Guid.NewGuid(),
            TransferId = transferId,
            ProductId = productId,
            LotId = lotId,
            Quantity = amount.Value
        };
    }
}

public enum CycleCountStatus
{
    Draft,
    Posted
}

public sealed class CycleCount : Entity
{
    private readonly List<CycleCountLine> _lines = [];

    private CycleCount()
    {
    }

    public Guid Id { get; private set; }
    public string CountNumber { get; private set; } = string.Empty;
    public Guid WarehouseId { get; private set; }
    public CycleCountStatus Status { get; private set; }
    public DateTime CountedAtUtc { get; private set; }
    public DateTime? PostedAtUtc { get; private set; }
    public Guid CreatedBy { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public Warehouse Warehouse { get; private set; } = null!;
    public IReadOnlyCollection<CycleCountLine> Lines => _lines.AsReadOnly();

    public static Result<CycleCount> Create(string number, Guid warehouseId, DateTime countedAt, Guid creator)
    {
        if (warehouseId == Guid.Empty || creator == Guid.Empty)
        {
            return Result.Failure<CycleCount>(InventoryDocumentErrors.IdentifiersRequired);
        }

        Result<string> countNumber = PurchaseReceipt.DocumentNumber(number);
        if (countNumber.IsFailure)
        {
            return Result.Failure<CycleCount>(countNumber.Error);
        }

        return new CycleCount
        {
            Id = Guid.NewGuid(),
            CountNumber = countNumber.Value,
            WarehouseId = warehouseId,
            CountedAtUtc = countedAt,
            CreatedBy = creator
        };
    }

    public Result Post(DateTime now)
    {
        if (Status == CycleCountStatus.Posted)
        {
            return Result.Success();
        }

        Status = CycleCountStatus.Posted;
        PostedAtUtc = now;
        return Result.Success();
    }
}

public sealed class CycleCountLine : Entity
{
    private CycleCountLine()
    {
    }

    public Guid Id { get; private set; }
    public Guid CycleCountId { get; private set; }
    public Guid LotId { get; private set; }
    public decimal CountedQuantity { get; private set; }
    public decimal? SystemQuantity { get; private set; }
    public decimal? VarianceQuantity { get; private set; }
    public string Reason { get; private set; } = string.Empty;

    public CycleCount CycleCount { get; private set; } = null!;
    public InventoryLot Lot { get; private set; } = null!;

    public static Result<CycleCountLine> Create(Guid cycleCountId, Guid lotId, decimal counted, string? reason = null)
    {
        Result<decimal> amount = InventoryQuantity.NonNegative(counted, InventoryDocumentErrors.InvalidQuantity);
        if (amount.IsFailure)
        {
            return Result.Failure<CycleCountLine>(amount.Error);
        }

        return new CycleCountLine
        {
            Id = Guid.NewGuid(),
            CycleCountId = cycleCountId,
            LotId = lotId,
            CountedQuantity = amount.Value,
            Reason = (reason ?? string.Empty).Trim()
        };
    }

    public Result Post(decimal system, string reason)
    {
        if (SystemQuantity.HasValue)
        {
            return Result.Failure(InventoryDocumentErrors.CountLineAlreadyPosted);
        }

        SystemQuantity = InventoryQuantity.Money(system);
        VarianceQuantity = InventoryQuantity.Money(CountedQuantity - system);
        string postedReason = (reason ?? string.Empty).Trim();
        if (postedReason.Length > 0)
        {
            Reason = postedReason;
        }

        return Result.Success();
    }
}
