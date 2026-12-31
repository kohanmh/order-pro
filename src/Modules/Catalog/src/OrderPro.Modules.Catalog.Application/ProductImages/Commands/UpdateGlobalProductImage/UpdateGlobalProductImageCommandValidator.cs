using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Catalog.Application.ProductImages.Commands.UpdateGlobalProductImage;

internal sealed class UpdateGlobalProductImageCommandValidator : AbstractValidator<UpdateGlobalProductImageCommand>
{
    public UpdateGlobalProductImageCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.ImagePath).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.AltText).MaximumLength(200);
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
