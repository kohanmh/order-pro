using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Documents;

namespace OrderPro.Modules.Inventory.Domain.CycleCounts;

public sealed class CycleCountLine : Entity<Guid>
{
    private CycleCountLine()
    {
    }

    private CycleCountLine(
        Guid id,
        Guid cycleCountId,
        Guid lotId,
        decimal countedQuantity,
        string reason)
        : base(id)
    {
        CycleCountId = cycleCountId;
        LotId = lotId;
        CountedQuantity = countedQuantity;
        Reason = reason;
    }

    public Guid CycleCountId { get; private set; }
    public Guid LotId { get; private set; }
    public decimal CountedQuantity { get; private set; }
    public decimal? SystemQuantity { get; private set; }
    public decimal? VarianceQuantity { get; private set; }
    public string Reason { get; private set; } = string.Empty;

    public CycleCount CycleCount { get; private set; } = null!;
    public InventoryLot Lot { get; private set; } = null!;

    internal static Result<CycleCountLine> Create(Guid cycleCountId, Guid lotId, decimal counted, string? reason = null)
    {
        Result<decimal> amount = InventoryQuantity.NonNegative(counted, InventoryDocumentErrors.InvalidQuantity);
        if (amount.IsFailure)
        {
            return Result.Failure<CycleCountLine>(amount.Error);
        }

        return new CycleCountLine(
            Guid.NewGuid(),
            cycleCountId,
            lotId,
            amount.Value,
            (reason ?? string.Empty).Trim());
    }

    internal Result Post(decimal system, string reason)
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
