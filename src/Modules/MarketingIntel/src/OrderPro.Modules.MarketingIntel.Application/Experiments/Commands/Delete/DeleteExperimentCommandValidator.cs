using FluentValidation;

namespace OrderPro.Modules.MarketingIntel.Application.Experiments.Commands.Delete;

internal sealed class DeleteExperimentCommandValidator : AbstractValidator<DeleteExperimentCommand>
{
    public DeleteExperimentCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
