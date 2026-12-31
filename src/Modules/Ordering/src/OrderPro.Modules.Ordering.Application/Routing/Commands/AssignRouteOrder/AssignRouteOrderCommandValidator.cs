using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Ordering.Application.Routing.Commands.AssignRouteOrder;

internal sealed class AssignRouteOrderCommandValidator : AbstractValidator<AssignRouteOrderCommand>
{
    public AssignRouteOrderCommandValidator()
    {
        RuleFor(x => x.RouteId).NotEmpty();
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
