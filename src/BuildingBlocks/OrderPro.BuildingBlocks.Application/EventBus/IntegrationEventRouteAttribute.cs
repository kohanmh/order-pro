namespace OrderPro.BuildingBlocks.Application.EventBus;

/// <summary>Stable consumer-owned routing metadata. Never derive persisted identity or queue names from CLR names.</summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class IntegrationEventRouteAttribute(Type contract, string source, string handlerKey, string endpoint, int version) : Attribute
{
    public Type Contract { get; } = contract;
    public string Source { get; } = source;
    public string HandlerKey { get; } = handlerKey;
    public string Endpoint { get; } = endpoint;
    public int Version { get; } = version;
}
