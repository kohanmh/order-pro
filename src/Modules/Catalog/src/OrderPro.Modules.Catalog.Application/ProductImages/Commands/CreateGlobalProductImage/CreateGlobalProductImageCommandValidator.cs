using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Catalog.Application.ProductImages.Commands.CreateGlobalProductImage;

internal sealed class CreateGlobalProductImageCommandValidator : AbstractValidator<CreateGlobalProductImageCommand>
{
    public CreateGlobalProductImageCommandValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.ImagePath).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.AltText).MaximumLength(200);
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
