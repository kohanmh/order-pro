using FluentValidation;

namespace OrderPro.Modules.MarketingIntel.Application.Scores.Commands.RecordCustomerScore;

internal sealed class RecordCustomerScoreCommandValidator : AbstractValidator<RecordCustomerScoreCommand>
{
    public RecordCustomerScoreCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.ScoreName).NotEmpty().MaximumLength(64);
    }
}
