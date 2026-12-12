using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.Modules.Finance.IntegrationEvents;

namespace OrderPro.Modules.Finance.Application.Invoices.Commands.RecordInvoiceIssuanceFailure;

internal sealed class RecordInvoiceIssuanceFailureCommandHandler(
    IEventBus bus,
    IDateTimeProvider clock)
    : ICommandHandler<RecordInvoiceIssuanceFailureCommand>
{
    public async Task<Result> Handle(
        RecordInvoiceIssuanceFailureCommand request,
        CancellationToken cancellationToken)
    {
        await bus.PublishAsync(
            new InvoiceIssuanceFailedIntegrationEvent(
                Guid.NewGuid(),
                clock.UtcNow,
                request.OrderId,
                request.Reason),
            cancellationToken);

        return Result.Success();
    }
}
