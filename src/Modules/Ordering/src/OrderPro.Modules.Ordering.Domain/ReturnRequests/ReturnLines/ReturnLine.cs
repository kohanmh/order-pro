
using OrderPro.Modules.Ordering.Domain.ReturnRequests;

namespace OrderPro.Modules.Ordering.Domain.ReturnRequests.ReturnLines;

public sealed class ReturnLine : AggregateRoot
{
    private ReturnLine()
    {
    }

    private ReturnLine(
        Guid id,
        Guid orderLineId,
        int quantity,
        string productNameSnapshot,
        string productSkuSnapshot,
        long unitPriceMinorUnits,
        string reason,
        string resolution)
        : base(id)
    {
        OrderLineId = orderLineId;
        Quantity = quantity;
        ProductNameSnapshot = productNameSnapshot;
        ProductSkuSnapshot = productSkuSnapshot;
        UnitPriceMinorUnits = unitPriceMinorUnits;
        Reason = reason;
        Resolution = resolution;
    }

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

        return new ReturnLine(
            Guid.NewGuid(),
            orderLineId,
            quantity,
            (name ?? string.Empty).Trim(),
            (sku ?? string.Empty).Trim(),
            price,
            (reason ?? string.Empty).Trim(),
            normalized);
    }

    internal void Attach(Guid returnId) => ReturnId = returnId;
}
