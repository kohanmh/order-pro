using FluentValidation;

namespace OrderPro.Modules.MarketingIntel.Application.ContentDrafts.Commands.Add;

internal sealed class CreateContentDraftCommandValidator : AbstractValidator<CreateContentDraftCommand>
{
    public CreateContentDraftCommandValidator()
    {
        RuleFor(x => x.CampaignId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Body).MaximumLength(4000);
    }
}
