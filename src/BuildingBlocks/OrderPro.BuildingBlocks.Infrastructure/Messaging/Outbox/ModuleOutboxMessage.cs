namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Outbox;

internal sealed class ModuleOutboxMessage
{
    public Guid Id { get; set; }
    public string Contract { get; set; } = null!;
    public string Body { get; set; } = null!;
    public string? Headers { get; set; }
    public Guid? CorrelationId { get; set; }
    public Guid? ConversationId { get; set; }
    public Guid? RequestId { get; set; }
    public string? Destination { get; set; }
    public string? RoutingKey { get; set; }
    public DateTime EnqueuedAt { get; set; }
    public DateTime AvailableAt { get; set; }
    public int Attempts { get; set; }
    public Guid? LeaseId { get; set; }
    public DateTime? LeaseUntil { get; set; }
    public DateTime? DeliveredAt { get; set; }
    public DateTime? FailedAt { get; set; }
    public string? Failure { get; set; }
}
