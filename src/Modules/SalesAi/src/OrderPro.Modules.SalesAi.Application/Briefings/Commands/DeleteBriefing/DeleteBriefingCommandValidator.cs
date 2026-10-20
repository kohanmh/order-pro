using FluentValidation;

namespace OrderPro.Modules.SalesAi.Application.Briefings.Commands.DeleteBriefing;

internal sealed class DeleteBriefingCommandValidator : AbstractValidator<DeleteBriefingCommand>
{
    public DeleteBriefingCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
