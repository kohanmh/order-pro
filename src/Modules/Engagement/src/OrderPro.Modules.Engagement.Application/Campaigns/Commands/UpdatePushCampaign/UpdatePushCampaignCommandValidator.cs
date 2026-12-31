using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Engagement.Application.Campaigns.Commands.UpdatePushCampaign;

internal sealed class UpdatePushCampaignCommandValidator : AbstractValidator<UpdatePushCampaignCommand>
{
    public UpdatePushCampaignCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ActorId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Body).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.AudienceKind).NotEmpty().MaximumLength(32);
        RuleFor(x => x.TargetPath).MaximumLength(500);
        RuleFor(x => x.MediaObjectKey).MaximumLength(500);
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
        RuleFor(x => x.RowVersion).NotEmpty();
    }
}
