using FluentValidation;

namespace OrderPro.Modules.Identity.Application.Users.Commands.RegisterUser;

internal sealed class RegisterUserCommandValidator : AbstractValidator<RegisterUserCommand>
{
    public RegisterUserCommandValidator()
    {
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
