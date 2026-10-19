using FluentValidation;

namespace OrderPro.Modules.FieldSales.Application.VerificationPolicy.Commands.Update;

internal sealed class UpdateVerificationPolicyCommandValidator : AbstractValidator<UpdateVerificationPolicyCommand>
{
    public UpdateVerificationPolicyCommandValidator()
    {
        RuleFor(x => x.PolicyId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Mode).NotEmpty().MaximumLength(4);
        RuleFor(x => x.RowVersion).NotEmpty();
    }
}
