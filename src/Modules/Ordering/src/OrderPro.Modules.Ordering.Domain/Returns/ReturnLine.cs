using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Domain.Returns;

public sealed class ReturnLine : Entity
{
    private ReturnLine()
    {
    }

    public Guid Id { get; private set; }
    public Guid ReturnId { get; private set; }
    public Guid OrderLineId { get; private set; }
    public int Quantity { get; private set; }
    public string ProductNameSnapshot { get; private set; } = null!;
    public string ProductSkuSnapshot { get; private set; } = null!;
    public long UnitPriceMinorUnits { get; private set; }
    public string Reason { get; private set; } = null!;
    public string Resolution { get; private set; } = "credit";

    public ReturnRequest ReturnRequest { get; private set; } = null!;

    public static Result<ReturnLine> Create(
        Guid orderLineId,
        int quantity,
        string name,
        string sku,
        long price,
        string reason,
        string resolution = "credit")
    {
        string normalized = (resolution ?? string.Empty).Trim().ToLowerInvariant();
        if (orderLineId == Guid.Empty || quantity <= 0 || price < 0 || normalized is not ("credit" or "replacement"))
        {
            return Result.Failure<ReturnLine>(ReturnErrors.InvalidLine);
        }

        return new ReturnLine
        {
            Id = Guid.NewGuid(),
            OrderLineId = orderLineId,
            Quantity = quantity,
            ProductNameSnapshot = (name ?? string.Empty).Trim(),
            ProductSkuSnapshot = (sku ?? string.Empty).Trim(),
            UnitPriceMinorUnits = price,
            Reason = (reason ?? string.Empty).Trim(),
            Resolution = normalized
        };
    }

    internal void Attach(Guid returnId) => ReturnId = returnId;
}
