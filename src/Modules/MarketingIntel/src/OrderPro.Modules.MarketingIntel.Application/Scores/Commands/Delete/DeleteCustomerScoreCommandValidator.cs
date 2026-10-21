using FluentValidation;

namespace OrderPro.Modules.MarketingIntel.Application.Scores.Commands.Delete;

internal sealed class DeleteCustomerScoreCommandValidator : AbstractValidator<DeleteCustomerScoreCommand>
{
    public DeleteCustomerScoreCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
