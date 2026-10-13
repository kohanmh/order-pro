using FluentValidation;

namespace OrderPro.Modules.Identity.Application.Users.Commands.LogoutUser;

internal sealed class LogoutUserCommandValidator : AbstractValidator<LogoutUserCommand>
{
    public LogoutUserCommandValidator()
    {
        RuleFor(command => command.RefreshToken).NotEmpty();
    }
}
