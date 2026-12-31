using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Engagement.Application.Campaigns.Commands.DeletePushCampaign;

internal sealed class DeletePushCampaignCommandValidator : AbstractValidator<DeletePushCampaignCommand>
{
    public DeletePushCampaignCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
