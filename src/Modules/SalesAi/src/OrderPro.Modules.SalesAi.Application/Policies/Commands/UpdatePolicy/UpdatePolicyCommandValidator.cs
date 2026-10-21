using FluentValidation;

namespace OrderPro.Modules.SalesAi.Application.Policies.Commands.UpdatePolicy;

internal sealed class UpdatePolicyCommandValidator : AbstractValidator<UpdatePolicyCommand>
{
    public UpdatePolicyCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.RuleJson).MaximumLength(4000);
    }
}
