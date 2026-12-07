namespace OrderPro.Modules.Identity.Application.Users.Commands.RegisterIdentity;

internal sealed class RegisterIdentityCommandValidator : AbstractValidator<RegisterIdentityCommand>
{
    public RegisterIdentityCommandValidator()
    {
        RuleFor(c => c.UserId).NotEmpty();
        RuleFor(c => c.FirstName).NotEmpty();
        RuleFor(c => c.LastName).NotEmpty();
        RuleFor(c => c.Mobile).NotEmpty();
        RuleFor(c => c.Email).NotEmpty();

        RuleFor(c => c.ConfirmPassword)
                .NotEmpty()
                .Equal(c => c.Password)
                .WithMessage("Passwords do not match.");
    }
}
