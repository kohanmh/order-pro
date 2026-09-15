using FluentValidation;

namespace OrderPro.Modules.Catalog.Application.Categories.Commands.CreateCategory;

internal sealed class CreateCategoryCommandValidator : AbstractValidator<CreateCategoryCommand>
{
    public CreateCategoryCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Slug).NotEmpty().MaximumLength(250);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
        RuleFor(x => x.ImagePath).MaximumLength(1000);
    }
}
