using OrderPro.BuildingBlocks.Application.Validation;

namespace OrderPro.Modules.Finance.Application.Credits.Commands.ReleaseCredit;

internal sealed class ReleaseCreditCommandValidator : AbstractValidator<ReleaseCreditCommand>
{
    public ReleaseCreditCommandValidator()
    {
        RuleFor(x => x.ReservationId).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
