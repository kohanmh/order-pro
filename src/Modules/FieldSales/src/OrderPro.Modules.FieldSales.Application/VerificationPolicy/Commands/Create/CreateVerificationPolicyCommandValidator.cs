using FluentValidation;

namespace OrderPro.Modules.FieldSales.Application.VerificationPolicy.Commands.Create;

internal sealed class CreateVerificationPolicyCommandValidator : AbstractValidator<CreateVerificationPolicyCommand>
{
    public CreateVerificationPolicyCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Mode).NotEmpty().MaximumLength(4);
    }
}
