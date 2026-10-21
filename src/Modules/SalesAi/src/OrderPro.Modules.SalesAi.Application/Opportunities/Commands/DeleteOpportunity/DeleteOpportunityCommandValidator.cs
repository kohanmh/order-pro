using FluentValidation;

namespace OrderPro.Modules.SalesAi.Application.Opportunities.Commands.DeleteOpportunity;

internal sealed class DeleteOpportunityCommandValidator : AbstractValidator<DeleteOpportunityCommand>
{
    public DeleteOpportunityCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
