using FluentValidation;

namespace OrderPro.Modules.Catalog.Application.Products.Commands.Activation;

internal sealed class ProductActivationCommandValidator : AbstractValidator<ProductActivationCommand>
{
    public ProductActivationCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}
