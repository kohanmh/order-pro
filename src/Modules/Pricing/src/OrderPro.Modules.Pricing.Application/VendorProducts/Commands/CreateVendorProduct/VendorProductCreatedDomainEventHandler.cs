using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Domain.VendorProducts.Events;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.Modules.Pricing.IntegrationEvents;

namespace OrderPro.Modules.Pricing.Application.VendorProducts.Commands.CreateVendorProduct;

internal sealed class VendorProductCreatedDomainEventHandler(ITransactionalEventPublisher<PricingWriteModule> bus)
    : DomainEventHandler<VendorProductCreatedDomainEvent>
{
    public override async Task Handle(
        VendorProductCreatedDomainEvent domainEvent,
        CancellationToken cancellationToken = default)
    {
        await bus.PublishAsync(
            new VendorProductCreatedIntegrationEvent(
                domainEvent.Id,
                domainEvent.OccurredOnUtc,
                domainEvent.VendorProductId,
                domainEvent.VendorId,
                domainEvent.VendorBranchId,
                domainEvent.ProductId,
                domainEvent.VendorSku,
                domainEvent.MinimumQuantity,
                domainEvent.IsActive,
                domainEvent.SourceVersion,
                domainEvent.SourceUpdatedAtUtc),
            new EventDeliveryOptions { TargetModules = ["catalog"] },
            cancellationToken);
    }
}
