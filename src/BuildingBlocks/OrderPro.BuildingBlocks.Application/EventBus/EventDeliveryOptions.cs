namespace OrderPro.BuildingBlocks.Application.EventBus;

public enum ConfirmationMode
{
    None,
    InboxPersisted
}

public sealed record EventDeliveryOptions
{
    public ConfirmationMode ConfirmationMode { get; init; }
    public IReadOnlyCollection<string> TargetModules { get; init; } = [];
    public int ContractVersion { get; init; } = 1;
    public Guid? CorrelationId { get; init; }
    public Guid? CausationId { get; init; }
    public IReadOnlyDictionary<string, string>? Headers { get; init; }
}
