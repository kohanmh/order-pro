using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.UpdateStore;

internal sealed class UpdateStoreCommandValidator : AbstractValidator<UpdateStoreCommand>
{
    public UpdateStoreCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(IdempotencyKey.MaxLength);
        RuleFor(x => x.DiscountPercent).InclusiveBetween(0, 100);
        RuleFor(x => x.CustomerId)
            .NotEqual(Guid.Empty)
            .WithErrorCode("NotEmptyValidator")
            .WithMessage("'Customer Id' must not be empty.")
            .When(x => x.CustomerId.HasValue);
        RuleFor(x => x.Name).MaximumLength(200);
        RuleFor(x => x.Code).MaximumLength(50);
    }
}
