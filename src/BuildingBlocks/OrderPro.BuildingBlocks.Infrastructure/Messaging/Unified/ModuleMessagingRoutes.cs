using System.Reflection;
using MassTransit;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

public sealed class ModuleMessagingRoutes
{
    internal const string ConfirmationContract = "orderpro:inbox-persisted:v1";
    internal const string ConfirmationHandler = "orderpro.inbox-persisted";
    private readonly Dictionary<(string Name, int Version), Type> outbound = [];
    private readonly List<InboxRoute> inbound = [];
    private readonly Dictionary<Type, List<Type>> domain = [];

    public ModuleMessagingRoutes(string module)
    {
        Module = ValidateModule(module);
    }

    internal string Module { get; }
    internal IReadOnlyList<InboxRoute> Inbound => inbound;
    internal IReadOnlyDictionary<(string Name, int Version), Type> Outbound => outbound;
    internal IReadOnlyDictionary<Type, List<Type>> Domain => domain;

    public void AddInboxHandler<TEvent, THandler>(string source, string handlerKey, int version = 1)
        where TEvent : class, IIntegrationEvent where THandler : IIntegrationEventHandler<TEvent> =>
        AddInboxHandler(typeof(TEvent), typeof(THandler), source, handlerKey, version);

    public void AddInboxHandler<TEvent>(Assembly assembly, string source, string handlerKey, int version = 1)
        where TEvent : class, IIntegrationEvent =>
        AddInboxHandler(typeof(TEvent), assembly.GetTypes().Single(type => !type.IsAbstract
            && type.IsAssignableTo(typeof(IIntegrationEventHandler<TEvent>))), source, handlerKey, version);

    public void AddOutgoing<TEvent>(int version = 1) where TEvent : class, IIntegrationEvent
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(version, 1);
        outbound.Add((MessageUrn.ForTypeString<TEvent>(), version), typeof(TEvent));
    }

    public void AddDomainHandler<TEvent, THandler>()
        where TEvent : class, IDomainEvent where THandler : IDomainEventHandler<TEvent>
    {
        if (!domain.TryGetValue(typeof(TEvent), out List<Type>? handlers))
        {
            handlers = [];
            domain.Add(typeof(TEvent), handlers);
        }

        if (handlers.Contains(typeof(THandler)))
        {
            throw new InvalidOperationException("The domain event handler is already registered.");
        }

        handlers.Add(typeof(THandler));
    }

    internal static string ValidateModule(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        string normalized = value.Trim().ToLowerInvariant();
        if (normalized.Length > 64 || normalized.Any(character => !char.IsAsciiLetterOrDigit(character) && character != '-'))
        {
            throw new ArgumentException("Expected a lowercase module routing name.", nameof(value));
        }

        return normalized;
    }

    internal static string Queue(string module) => $"orderpro-module-{module}";

    private void AddInboxHandler(Type contract, Type handler, string source, string handlerKey, int version)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(handlerKey);
        if (version < 1 || handlerKey.Length > 160 || handlerKey == ConfirmationHandler
            || inbound.Any(route => route.HandlerKey == handlerKey))
        {
            throw new ArgumentException("Invalid or duplicate inbox handler identity.", nameof(handlerKey));
        }

        inbound.Add(new InboxRoute(contract, handler, ValidateModule(source), handlerKey, version));
    }

    internal sealed record InboxRoute(Type Contract, Type Handler, string Source, string HandlerKey, int Version)
    {
        internal string ContractName => MessageUrn.ForTypeString(Contract);
    }
}
