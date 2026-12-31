using OrderPro.BuildingBlocks.Application.Validation;

namespace OrderPro.Modules.Inventory.Application.Lots.Commands.ReleaseReturnLot;

internal sealed class ReleaseReturnLotCommandValidator : AbstractValidator<ReleaseReturnLotCommand>
{
    public ReleaseReturnLotCommandValidator()
    {
        RuleFor(x => x.ActorUserId).NotEmpty();
        RuleFor(x => x.LotId).NotEmpty();
        RuleFor(x => x.InspectionReference).NotEmpty().MaximumLength(255);
        RuleFor(x => x.InspectionOutcome).NotEmpty().MaximumLength(40);
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
