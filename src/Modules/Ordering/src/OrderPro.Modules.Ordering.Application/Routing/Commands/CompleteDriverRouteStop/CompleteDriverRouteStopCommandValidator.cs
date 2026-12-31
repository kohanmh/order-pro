using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Ordering.Application.Routing.Commands.CompleteDriverRouteStop;

internal sealed class CompleteDriverRouteStopCommandValidator : AbstractValidator<CompleteDriverRouteStopCommand>
{
    public CompleteDriverRouteStopCommandValidator()
    {
        RuleFor(x => x.StopId).NotEmpty();
        RuleFor(x => x.DriverId).NotEmpty();
        RuleFor(x => x.Action).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
