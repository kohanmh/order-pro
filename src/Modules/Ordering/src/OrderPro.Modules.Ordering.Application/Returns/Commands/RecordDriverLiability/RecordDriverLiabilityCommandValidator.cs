using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Ordering.Application.Returns.Commands.RecordDriverLiability;

internal sealed class RecordDriverLiabilityCommandValidator : AbstractValidator<RecordDriverLiabilityCommand>
{
    public RecordDriverLiabilityCommandValidator()
    {
        RuleFor(x => x.ActorId).NotEmpty();
        RuleFor(x => x.DriverId).NotEmpty();
        RuleFor(x => x.RouteId).NotEmpty();
        RuleFor(x => x.OrderLineId).NotEmpty();
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.UnitPriceMinorUnits).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Reason).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
        RuleFor(x => x.Note).MaximumLength(300);
    }
}
