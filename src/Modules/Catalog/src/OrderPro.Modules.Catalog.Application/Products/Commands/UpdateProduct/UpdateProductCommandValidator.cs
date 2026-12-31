using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Catalog.Application.Products.Commands.UpdateProduct;

internal sealed class UpdateProductCommandValidator : AbstractValidator<UpdateProductCommand>
{
    public UpdateProductCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(300);
        RuleFor(x => x.Slug).NotEmpty().MaximumLength(350);
        RuleFor(x => x.Sku).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Unit).NotEmpty().MaximumLength(20);
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
        RuleFor(x => x.Barcode).MaximumLength(100);
        RuleFor(x => x.OutsourceId).MaximumLength(500);
        RuleFor(x => x.Images)
            .Must(images => images is null || images.Count(item => item.IsPrimary) <= 1);
        RuleForEach(x => x.Images).ChildRules(image =>
        {
            image.RuleFor(item => item.ImagePath).NotEmpty().MaximumLength(1000);
            image.RuleFor(item => item.AltText).MaximumLength(200);
        });
    }
}
