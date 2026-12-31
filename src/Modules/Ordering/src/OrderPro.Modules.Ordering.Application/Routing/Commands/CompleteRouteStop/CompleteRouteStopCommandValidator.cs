using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Ordering.Application.Routing.Commands.CompleteRouteStop;

internal sealed class CompleteRouteStopCommandValidator : AbstractValidator<CompleteRouteStopCommand>
{
    public CompleteRouteStopCommandValidator()
    {
        RuleFor(x => x.RouteId).NotEmpty();
        RuleFor(x => x.StopId).NotEmpty();
        RuleFor(x => x.Action).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
