namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Outbox;

public sealed record ModuleOutboxMetadata(
    Guid? CorrelationId = null, Guid? ConversationId = null, Guid? RequestId = null,
    Uri? Destination = null, string? RoutingKey = null, IReadOnlyDictionary<string, string>? Headers = null);
