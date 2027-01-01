using MediatR;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Exceptions;
using OrderPro.Modules.Catalog.Application.VendorProductReadModels.Commands.CreateVendorProductReadModel;
using OrderPro.Modules.Pricing.IntegrationEvents;

namespace OrderPro.Modules.Catalog.Presentation.VendorProductReadModels.Events;

[IntegrationEventRoute(typeof(VendorProductArchivedIntegrationEvent), "pricing", "catalog.vendor-product-archived", "vendor-product-archived-integration-event", 1)]
internal sealed class VendorProductArchivedIntegrationEventHandler(ISender sender)
    : IntegrationEventHandler<VendorProductArchivedIntegrationEvent>
{
    public override async Task Handle(
        VendorProductArchivedIntegrationEvent integrationEvent,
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
