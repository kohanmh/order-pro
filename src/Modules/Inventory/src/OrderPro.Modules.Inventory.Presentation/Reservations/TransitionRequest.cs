namespace OrderPro.Modules.Inventory.Presentation.Reservations;

internal sealed class TransitionRequest
{
    public string IdempotencyKey { get; init; } = string.Empty;
    public Guid CorrelationId { get; init; }
}
