using FluentValidation;

namespace OrderPro.Modules.Identity.Application.Users.Commands.ReplaceUserProductCategories;

internal sealed class ReplaceUserProductCategoriesCommandValidator : AbstractValidator<ReplaceUserProductCategoriesCommand>
{
    public ReplaceUserProductCategoriesCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.CategoryIds).NotNull();
        RuleForEach(x => x.CategoryIds).NotEmpty();
    }
}
