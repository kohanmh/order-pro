using FluentValidation;

namespace OrderPro.Modules.MarketingIntel.Application.ContentDrafts.Commands.Update;

internal sealed class UpdateContentDraftCommandValidator : AbstractValidator<UpdateContentDraftCommand>
{
    public UpdateContentDraftCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.CampaignId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Body).MaximumLength(4000);
        RuleFor(x => x.PolicyFlagsJson).MaximumLength(2000);
    }
}
