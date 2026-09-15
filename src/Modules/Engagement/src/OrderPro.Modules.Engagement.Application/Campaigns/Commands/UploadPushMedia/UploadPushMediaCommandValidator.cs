using FluentValidation;

namespace OrderPro.Modules.Engagement.Application.Campaigns.Commands.UploadPushMedia;

internal sealed class UploadPushMediaCommandValidator : AbstractValidator<UploadPushMediaCommand>
{
    public UploadPushMediaCommandValidator()
    {
        RuleFor(x => x.MediaType).NotEmpty().MaximumLength(20);
        RuleFor(x => x.Content).NotNull();
        RuleFor(x => x.FileName).NotEmpty().MaximumLength(260);
    }
}
