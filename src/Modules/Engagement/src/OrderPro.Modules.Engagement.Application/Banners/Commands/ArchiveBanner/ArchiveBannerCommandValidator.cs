using FluentValidation;

namespace OrderPro.Modules.Engagement.Application.Banners.Commands.ArchiveBanner;

internal sealed class ArchiveBannerCommandValidator : AbstractValidator<ArchiveBannerCommand>
{
    public ArchiveBannerCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}
