using FluentValidation;

namespace OrderPro.Modules.Engagement.Application.Campaigns.Commands.QueuePushCampaign;

internal sealed class QueuePushCampaignCommandValidator : AbstractValidator<QueuePushCampaignCommand>
{
    public QueuePushCampaignCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
        RuleFor(x => x.RowVersion).NotEmpty();
    }
}
