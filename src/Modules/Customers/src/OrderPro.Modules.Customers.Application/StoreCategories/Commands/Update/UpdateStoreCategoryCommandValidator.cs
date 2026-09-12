using FluentValidation;

namespace OrderPro.Modules.Customers.Application.StoreCategories.Commands.Update;

internal sealed class UpdateStoreCategoryCommandValidator : AbstractValidator<UpdateStoreCategoryCommand>
{
    public UpdateStoreCategoryCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty().WithMessage("Id is required.");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Name is required.")
            .MaximumLength(100).WithMessage("Name cannot exceed 100 characters.");

        RuleFor(x => x.DiscountPercent)
            .InclusiveBetween(0, 100).WithMessage("Discount percent must be between 0 and 100.");

        RuleFor(x => x.SortOrder)
            .GreaterThanOrEqualTo(0).WithMessage("Sort order must be zero or positive.");
    }
}