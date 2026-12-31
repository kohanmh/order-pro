namespace OrderPro.Modules.Inventory.Domain.Stock;

public sealed class StockMovement : AggregateRoot<Guid>
{
    public const int MaxLedgerKeyLength = 180;

    private StockMovement()
    {
    }

    private StockMovement(
        Guid id,
        Guid stockId,
        decimal quantity,
        string movementType,
        string idempotencyKey,
        Guid correlationId,
        decimal balanceAfter,
        DateTime createdAtUtc)
        : base(id)
    {
        StockId = stockId;
        Quantity = quantity;
        MovementType = movementType;
        IdempotencyKey = idempotencyKey;
        CorrelationId = correlationId;
        BalanceAfter = balanceAfter;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid StockId { get; private set; }
    public decimal Quantity { get; private set; }
    public string MovementType { get; private set; } = string.Empty;
    public string IdempotencyKey { get; private set; } = string.Empty;
    public Guid CorrelationId { get; private set; }
    public decimal BalanceAfter { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public static Result<StockMovement> Reservation(Stock stock, decimal quantity, string key, Guid correlationId, DateTime now) =>
        Create(stock, quantity, "reservation", key, correlationId, now);

    public static Result<StockMovement> Create(
        Stock stock,
        decimal quantity,
        string type,
        string key,
        Guid correlationId,
        DateTime now)
    {
        Result<decimal> amount = InventoryQuantity.Positive(Math.Abs(quantity), StockErrors.InvalidQuantity);
        if (amount.IsFailure)
        {
            return Result.Failure<StockMovement>(amount.Error);
        }

        Result<string> idempotencyKey = InventoryText.Required(key, MaxLedgerKeyLength, StockErrors.InvalidIdempotencyKey);
        if (idempotencyKey.IsFailure)
        {
            return Result.Failure<StockMovement>(idempotencyKey.Error);
        }

        return new StockMovement(
            Guid.NewGuid(),
            stock.Id,
            amount.Value,
            type,
            idempotencyKey.Value,
            correlationId,
            InventoryQuantity.Money(stock.OnHandQuantity),
            now);
    }
}
