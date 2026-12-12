namespace OrderPro.Modules.Finance.Application.Credits.Commands.CommitCredit;

internal sealed class CommitCreditCommandValidator : AbstractValidator<CommitCreditCommand>
{
    public CommitCreditCommandValidator()
    {
        RuleFor(x => x.ReservationId).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}
