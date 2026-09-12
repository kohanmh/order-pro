using FluentValidation;

namespace OrderPro.Modules.Customers.Application.StoreCategories.Commands.Delete;

internal sealed class DeleteStoreCategoryCommandValidator : AbstractValidator<DeleteStoreCategoryCommand>
{
    public DeleteStoreCategoryCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty().WithMessage("Id is required.");
    }
}