using FluentValidation;

namespace OrderPro.Modules.Inventory.Application.Lots.Commands.ReleaseReturnLot;

internal sealed class ReleaseReturnLotCommandValidator : AbstractValidator<ReleaseReturnLotCommand>
{
    public ReleaseReturnLotCommandValidator()
    {
        RuleFor(x => x.ActorUserId).NotEmpty();
        RuleFor(x => x.LotId).NotEmpty();
    }
}
