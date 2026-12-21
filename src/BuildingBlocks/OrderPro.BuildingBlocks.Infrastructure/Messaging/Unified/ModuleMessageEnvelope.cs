using OrderPro.BuildingBlocks.Application.EventBus;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

public sealed record ModuleMessageEnvelope(
    Guid MessageId, Guid EventId, string SourceModule, string TargetModule,
    string Contract, int ContractVersion, string Content, ConfirmationMode ConfirmationMode,
    Guid? CorrelationId, Guid? CausationId)
{
    internal sealed record Receipt(Guid MessageId, Guid EventId, string OriginalSource,
        string Destination, ConfirmationMode Mode);
}
