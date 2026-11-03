using FluentValidation;

namespace OrderPro.Modules.Identity.Application.Users.Commands.UpdateUserStatus;

internal sealed class UpdateUserStatusCommandValidator : AbstractValidator<UpdateUserStatusCommand>
{
    public UpdateUserStatusCommandValidator()
    {
        RuleFor(command => command.UserId).NotEmpty();
        RuleFor(command => command.Status).IsInEnum();
    }
}
