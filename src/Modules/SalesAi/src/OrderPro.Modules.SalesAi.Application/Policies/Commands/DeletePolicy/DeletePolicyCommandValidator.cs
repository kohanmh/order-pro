using FluentValidation;

namespace OrderPro.Modules.SalesAi.Application.Policies.Commands.DeletePolicy;

internal sealed class DeletePolicyCommandValidator : AbstractValidator<DeletePolicyCommand>
{
    public DeletePolicyCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
