using FluentValidation;

namespace OrderPro.Modules.Customers.Application.CustomerCategories.Commands.Delete;

internal sealed class DeleteCustomerCategoryCommandValidator : AbstractValidator<DeleteCustomerCategoryCommand>
{
    public DeleteCustomerCategoryCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty().WithMessage("Id is required.");
    }
}