using OrderPro.Modules.Inventory.Domain.Warehouses;
using OrderPro.Modules.Inventory.Domain.Documents;

namespace OrderPro.Modules.Inventory.Domain.CycleCounts;

public sealed class CycleCount : AggregateRoot<Guid>
{
    private readonly List<CycleCountLine> _lines = [];

    private CycleCount()
    {
    }

    private CycleCount(
        Guid id,
        string countNumber,
        Guid warehouseId,
        DateTime countedAtUtc,
        Guid createdBy)
        : base(id)
    {
        CountNumber = countNumber;
        WarehouseId = warehouseId;
        CountedAtUtc = countedAtUtc;
        CreatedBy = createdBy;
    }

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

        Result<string> countNumber = InventoryDocumentNumber.Normalize(number);
        if (countNumber.IsFailure)
        {
            return Result.Failure<CycleCount>(countNumber.Error);
        }

        return new CycleCount(Guid.NewGuid(), countNumber.Value, warehouseId, countedAt, creator);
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

    public Result AddLine(Guid lotId, decimal counted, string? reason = null)
    {
        if (Status == CycleCountStatus.Posted)
        {
            return Result.Failure(InventoryDocumentErrors.CountLineAlreadyPosted);
        }

        if (lotId == Guid.Empty)
        {
            return Result.Failure(InventoryDocumentErrors.IdentifiersRequired);
        }

        Result<CycleCountLine> line = CycleCountLine.Create(Id, lotId, counted, reason);
        if (line.IsFailure)
        {
            return Result.Failure(line.Error);
        }

        _lines.Add(line.Value);
        return Result.Success();
    }

    public Result PostLine(Guid lineId, decimal system, string reason)
    {
        CycleCountLine? line = _lines.Find(item => item.Id == lineId);
        if (line is null)
        {
            return Result.Failure(InventoryDocumentErrors.CycleCountLineNotFound(lineId));
        }

        return line.Post(system, reason);
    }
}
