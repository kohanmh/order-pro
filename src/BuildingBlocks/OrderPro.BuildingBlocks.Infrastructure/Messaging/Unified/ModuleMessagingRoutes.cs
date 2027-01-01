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
    internal const string ContractVersionHeader = "OrderPro-Contract-Version";
    internal const string SourceModuleHeader = "OrderPro-Source-Module";
    private readonly Dictionary<(string Name, int Version), Type> outbound = [];
    private readonly List<InboxRoute> inbound = [];
    private readonly Dictionary<Type, List<Type>> domain = [];
    private Func<Exception, int, DomainDeliveryFailure>? domainFailurePolicy;

    public ModuleMessagingRoutes(string module, bool preserveLegacyTypedInbox = false)
    {
        Module = ValidateModule(module);
        PreserveLegacyTypedInbox = preserveLegacyTypedInbox;
    }

    internal string Module { get; }
    internal bool PreserveLegacyTypedInbox { get; }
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

    public void AddOutgoing<TEvent>(int version = 1) where TEvent : class, IIntegrationEvent =>
        AddOutgoing(typeof(TEvent), version);

    internal void AddOutgoing(Type contract, int version)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(version, 1);
        outbound.Add((MessageUrn.ForTypeString(contract), version), contract);
    }

    public void AddDomainHandler<TEvent, THandler>()
        where TEvent : class, IDomainEvent where THandler : IDomainEventHandler<TEvent> =>
        AddDomainHandler(typeof(TEvent), typeof(THandler));

    internal void AddDomainHandler(Type contract, Type handler)
    {
        if (!domain.TryGetValue(contract, out List<Type>? handlers))
        {
            handlers = [];
            domain.Add(contract, handlers);
        }

        if (handlers.Contains(handler))
        {
            throw new InvalidOperationException("The domain event handler is already registered.");
        }

        handlers.Add(handler);
    }

    /// <summary>Optional module policy for classified domain-handler failures and retry timing.</summary>
    public void SetDomainFailurePolicy(Func<Exception, int, DomainDeliveryFailure> policy)
    {
        ArgumentNullException.ThrowIfNull(policy);
        if (domainFailurePolicy is not null)
        {
            throw new InvalidOperationException("The domain failure policy is already registered.");
        }

        domainFailurePolicy = policy;
    }

    internal DomainDeliveryFailure? ClassifyDomainFailure(Exception exception, int attempt) =>
        domainFailurePolicy?.Invoke(exception, attempt);
    /// <summary>Sets the actual source for typed state-machine publications instead of forwarding inbound module headers.</summary>
    public static void SetTypedPublishSource<T>(PublishContext<T> context, string module, int version = 1) where T : class
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentOutOfRangeException.ThrowIfLessThan(version, 1);
        context.Headers.Set(SourceModuleHeader, ValidateModule(module));
        context.Headers.Set(ContractVersionHeader, version.ToString(System.Globalization.CultureInfo.InvariantCulture));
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

    internal void AddInboxHandler(Type contract, Type handler, string source, string handlerKey, int version)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(handlerKey);
        var registration = new InboxRoute(contract, handler, ValidateModule(source), handlerKey, version);
        if (version < 1 || handlerKey.Length > 160 || !string.Equals(handlerKey, handlerKey.Trim(), StringComparison.Ordinal)
            || string.Equals(handlerKey, ConfirmationHandler, StringComparison.OrdinalIgnoreCase)
            || inbound.Any(route => Conflicts(route, registration)))
        {
            throw new ArgumentException("Invalid or duplicate inbox handler identity.", nameof(handlerKey));
        }

        inbound.Add(registration);
    }

    private static bool Conflicts(InboxRoute route, InboxRoute registration)
    {
        bool sameContract = route.ContractName == registration.ContractName && route.Source == registration.Source;
        bool sameHandlerKey = string.Equals(route.HandlerKey, registration.HandlerKey, StringComparison.OrdinalIgnoreCase);
        if (sameHandlerKey && (!sameContract || route.Version == registration.Version || route.HandlerKey != registration.HandlerKey))
        {
            return true;
        }

        return sameContract && route.Version == registration.Version
            && (route.Contract != registration.Contract || route.Handler == registration.Handler);
    }

    internal sealed record InboxRoute(Type Contract, Type Handler, string Source, string HandlerKey, int Version)
    {
        internal string ContractName => MessageUrn.ForTypeString(Contract);
    }
}
