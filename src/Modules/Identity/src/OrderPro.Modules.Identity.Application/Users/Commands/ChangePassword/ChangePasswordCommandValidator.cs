using FluentValidation;

namespace OrderPro.Modules.Identity.Application.Users.Commands.ChangePassword;

internal sealed class ChangePasswordCommandValidator : AbstractValidator<ChangePasswordCommand>
{
    public ChangePasswordCommandValidator()
    {
        RuleFor(c => c.UserId).NotEmpty();
        RuleFor(c => c.CurrentPassword).NotEmpty();
        RuleFor(c => c.NewPassword).NotEmpty().NotEqual(c => c.CurrentPassword);
        RuleFor(c => c.NewConfirmPassword)
            .NotEmpty()
            .Equal(c => c.NewPassword)
            .WithMessage("Passwords do not match.");
    }
}
