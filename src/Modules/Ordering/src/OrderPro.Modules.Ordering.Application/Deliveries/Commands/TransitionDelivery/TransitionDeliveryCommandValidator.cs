using FluentValidation;

namespace OrderPro.Modules.Ordering.Application.Deliveries.Commands.TransitionDelivery;

internal sealed class TransitionDeliveryCommandValidator : AbstractValidator<TransitionDeliveryCommand>
{
    public TransitionDeliveryCommandValidator()
    {
        RuleFor(x => x.AssignmentId).NotEmpty();
        RuleFor(x => x.DriverId).NotEmpty();
        RuleFor(x => x.Action).NotEmpty();
        RuleFor(x => x.ClientOperationId).NotEmpty().MaximumLength(160);
    }
}
