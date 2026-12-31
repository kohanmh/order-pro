using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Engagement.Application.Banners.Commands.CreateBanner;

internal sealed class CreateBannerCommandValidator : AbstractValidator<CreateBannerCommand>
{
    public CreateBannerCommandValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.MediaObjectKey).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.TargetPath).MaximumLength(500);
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
        RuleForEach(x => x.CustomerIds).NotEmpty();
        RuleForEach(x => x.CustomerCategoryIds).NotEmpty();
    }
}
