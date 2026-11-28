using OrderPro.Modules.Ordering.Domain.Carts;
using FluentValidation;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.ClearCartGroup;

internal sealed class ClearCartGroupCommandValidator : AbstractValidator<ClearCartGroupCommand>
{
    public ClearCartGroupCommandValidator()
    {
        RuleFor(x => x.ActorUserId).NotEmpty();
        RuleFor(x => x.CartId).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
        RuleFor(x => x.VendorBranchId)
            .Must(id => !id.HasValue || id.Value != Guid.Empty)
            .WithMessage(CartErrors.VendorBranchRequired.Description);
    }
}
