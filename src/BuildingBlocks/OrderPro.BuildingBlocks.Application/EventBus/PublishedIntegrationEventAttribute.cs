namespace OrderPro.BuildingBlocks.Application.EventBus;

/// <summary>Opts a publisher-owned contract version into the shared transactional Outbox.</summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class PublishedIntegrationEventAttribute(int version) : Attribute
{
    public int Version { get; } = version;
}
