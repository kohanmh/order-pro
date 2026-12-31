using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Engagement.Application.Banners.Commands.UpdateBanner;

internal sealed class UpdateBannerCommandValidator : AbstractValidator<UpdateBannerCommand>
{
    public UpdateBannerCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.MediaObjectKey).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.TargetPath).MaximumLength(500);
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleForEach(x => x.CustomerIds).NotEmpty();
        RuleForEach(x => x.CustomerCategoryIds).NotEmpty();
    }
}
