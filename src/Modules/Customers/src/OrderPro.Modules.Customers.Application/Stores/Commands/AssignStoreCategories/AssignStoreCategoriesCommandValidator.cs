using FluentValidation;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.AssignStoreCategories;

internal sealed class AssignStoreCategoriesCommandValidator : AbstractValidator<AssignStoreCategoriesCommand>
{
    public AssignStoreCategoriesCommandValidator()
    {
        RuleFor(x => x.StoreId).NotEmpty();
        RuleFor(x => x.CategoryIds).NotNull().NotEmpty();
        RuleForEach(x => x.CategoryIds).NotEmpty();
    }
}
