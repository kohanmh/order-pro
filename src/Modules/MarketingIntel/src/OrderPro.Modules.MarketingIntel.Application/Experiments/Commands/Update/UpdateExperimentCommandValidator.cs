using FluentValidation;

namespace OrderPro.Modules.MarketingIntel.Application.Experiments.Commands.Update;

internal sealed class UpdateExperimentCommandValidator : AbstractValidator<UpdateExperimentCommand>
{
    public UpdateExperimentCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Hypothesis).MaximumLength(500);
        RuleFor(x => x.PrimaryMetric).MaximumLength(80);
        RuleFor(x => x.GuardrailMetric).MaximumLength(80);
    }
}
