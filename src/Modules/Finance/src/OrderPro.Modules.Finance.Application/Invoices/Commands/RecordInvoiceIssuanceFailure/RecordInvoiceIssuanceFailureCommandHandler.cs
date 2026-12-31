using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.Modules.Finance.IntegrationEvents;

namespace OrderPro.Modules.Finance.Application.Invoices.Commands.RecordInvoiceIssuanceFailure;

internal sealed class RecordInvoiceIssuanceFailureCommandHandler(
    ITransactionalEventPublisher<FinanceWriteModule> bus,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork)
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

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
