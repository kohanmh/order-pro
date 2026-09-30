using FluentValidation;

namespace OrderPro.Modules.Identity.Application.Users.Commands.AssignProductCategory;

internal sealed class AssignUserProductCategoryCommandValidator : AbstractValidator<AssignUserProductCategoryCommand>
{
    public AssignUserProductCategoryCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.CategoryId).NotEmpty();
    }
}
