using FluentValidation;

namespace OrderPro.Modules.Catalog.Application.Products.Commands.RepairProductsWithoutCategory;

internal sealed class RepairProductsWithoutCategoryCommandValidator
    : AbstractValidator<RepairProductsWithoutCategoryCommand>
{
    public RepairProductsWithoutCategoryCommandValidator()
    {
        RuleFor(x => x.Action).NotEmpty().MaximumLength(20);
    }
}
