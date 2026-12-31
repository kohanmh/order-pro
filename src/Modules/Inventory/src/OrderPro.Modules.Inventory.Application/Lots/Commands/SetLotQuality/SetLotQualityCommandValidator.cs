using OrderPro.BuildingBlocks.Application.Validation;

namespace OrderPro.Modules.Inventory.Application.Lots.Commands.SetLotQuality;

internal sealed class SetLotQualityCommandValidator : AbstractValidator<SetLotQualityCommand>
{
    public SetLotQualityCommandValidator()
    {
        RuleFor(x => x.ActorUserId).NotEmpty();
        RuleFor(x => x.LotId).NotEmpty();
        RuleFor(x => x.Status).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(255);
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
