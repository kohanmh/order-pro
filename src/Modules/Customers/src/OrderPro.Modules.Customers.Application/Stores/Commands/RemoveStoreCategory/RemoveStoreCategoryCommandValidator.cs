using FluentValidation;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.RemoveStoreCategory;

internal sealed class RemoveStoreCategoryCommandValidator : AbstractValidator<RemoveStoreCategoryCommand>
{
    public RemoveStoreCategoryCommandValidator()
    {
        RuleFor(x => x.StoreId).NotEmpty();
        RuleFor(x => x.CategoryId).NotEmpty();
    }
}
