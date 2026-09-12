using FluentValidation;

namespace OrderPro.Modules.Customers.Application.CustomerCategories.Commands.Update;

internal sealed class UpdateCustomerCategoryCommandValidator : AbstractValidator<UpdateCustomerCategoryCommand>
{
    public UpdateCustomerCategoryCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty().WithMessage("Id is required.");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Name is required.")
            .MaximumLength(200).WithMessage("Name cannot exceed 200 characters.");

        RuleFor(x => x.Slug)
            .NotEmpty().WithMessage("Slug is required.")
            .MaximumLength(250).WithMessage("Slug cannot exceed 250 characters.");

        RuleFor(x => x.Color)
            .NotEmpty().WithMessage("Color is required.")
            .MaximumLength(7).WithMessage("Color cannot exceed 7 characters.");

        RuleFor(x => x.SortOrder)
            .GreaterThanOrEqualTo(0).WithMessage("Sort order must be 0 or greater.");
    }
}