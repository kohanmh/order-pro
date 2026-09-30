using FluentValidation;

namespace OrderPro.Modules.Identity.Application.Users.Commands.RemoveProductCategory;

internal sealed class RemoveUserProductCategoryCommandValidator : AbstractValidator<RemoveUserProductCategoryCommand>
{
    public RemoveUserProductCategoryCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.CategoryId).NotEmpty();
    }
}
