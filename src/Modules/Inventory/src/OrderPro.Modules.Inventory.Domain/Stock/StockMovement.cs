using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Inventory.Domain.Stock;

public sealed class StockMovement : Entity
{
    private StockMovement()
    {
    }

    public Guid Id { get; private set; }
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

        Result<string> idempotencyKey = InventoryText.Required(key, 180, StockErrors.InvalidIdempotencyKey);
        if (idempotencyKey.IsFailure)
        {
            return Result.Failure<StockMovement>(idempotencyKey.Error);
        }

        return new StockMovement
        {
            Id = Guid.NewGuid(),
            StockId = stock.Id,
            Quantity = amount.Value,
            MovementType = type,
            IdempotencyKey = idempotencyKey.Value,
            CorrelationId = correlationId,
            BalanceAfter = InventoryQuantity.Money(stock.OnHandQuantity),
            CreatedAtUtc = now
        };
    }
}
