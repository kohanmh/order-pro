using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.OpenCart;

internal sealed class OpenCartCommandValidator : AbstractValidator<OpenCartCommand>
{
    public OpenCartCommandValidator()
    {
        RuleFor(x => x.ActorUserId).NotEmpty();
        RuleFor(x => x.BearerToken).NotEmpty();
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
