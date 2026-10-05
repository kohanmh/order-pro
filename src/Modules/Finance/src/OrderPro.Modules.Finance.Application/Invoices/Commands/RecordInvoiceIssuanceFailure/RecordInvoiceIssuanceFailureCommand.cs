using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.IntegrationEvents;

namespace OrderPro.Modules.Finance.Application.Invoices.Commands.RecordInvoiceIssuanceFailure;

public sealed record RecordInvoiceIssuanceFailureCommand(Guid OrderId, string Reason) : ICommand;

internal sealed class RecordInvoiceIssuanceFailureCommandValidator
    : AbstractValidator<RecordInvoiceIssuanceFailureCommand>
{
    public RecordInvoiceIssuanceFailureCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}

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
