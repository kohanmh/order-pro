using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Ordering.Application.Routing.Commands.CreateDeliveryRoute;

internal sealed class CreateDeliveryRouteCommandValidator : AbstractValidator<CreateDeliveryRouteCommand>
{
    public CreateDeliveryRouteCommandValidator()
    {
        RuleFor(x => x.RouteNumber).NotEmpty();
        RuleFor(x => x.VendorBranchId).NotEmpty();
        RuleFor(x => x.DriverId).NotEmpty();
        RuleFor(x => x.Stops).NotNull();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
