using MediatR;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Exceptions;
using OrderPro.Modules.Catalog.Application.VendorProductReadModels.Commands.CreateVendorProductReadModel;
using OrderPro.Modules.Pricing.IntegrationEvents;

namespace OrderPro.Modules.Catalog.Presentation.VendorProductReadModels.Events;

[IntegrationEventRoute(typeof(VendorProductCreatedIntegrationEvent), "pricing", "catalog.vendor-product-created", "vendor-product-created-integration-event", 1)]
internal sealed class VendorProductCreatedIntegrationEventHandler(ISender sender)
    : IntegrationEventHandler<VendorProductCreatedIntegrationEvent>
{
    public override async Task Handle(
        VendorProductCreatedIntegrationEvent integrationEvent,
        CancellationToken cancellationToken = default)
    {
        var command = new CreateVendorProductReadModelCommand(
            integrationEvent.VendorProductId,
            integrationEvent.VendorId,
            integrationEvent.VendorBranchId,
            integrationEvent.ProductId,
            integrationEvent.VendorSku,
            integrationEvent.MinimumQuantity,
            integrationEvent.IsActive,
            integrationEvent.SourceVersion,
            integrationEvent.SourceUpdatedAtUtc);

        Result result = await sender.Send(command, cancellationToken);

        if (result.IsFailure)
        {
            throw new OrderProException(nameof(CreateVendorProductReadModelCommand), result.Error);
        }
    }
}
