using FluentValidation;
using OrderPro.Modules.Identity.Domain.Users;

namespace OrderPro.Modules.Identity.Application.Users.Commands.UpdateUser;

internal sealed class UpdateUserCommandValidator : AbstractValidator<UpdateUserCommand>
{
    public UpdateUserCommandValidator()
    {
        RuleFor(command => command.UserId).NotEmpty();
        RuleFor(command => command.FirstName).NotEmpty().MaximumLength(150);
        RuleFor(command => command.LastName).NotEmpty().MaximumLength(150);
        RuleFor(command => command.Username).MaximumLength(150);
        RuleFor(command => command.Email).NotEmpty().MaximumLength(250).EmailAddress();
        RuleFor(command => command.Mobile).NotEmpty().MaximumLength(20);
        RuleFor(command => command.Position).MaximumLength(100);
        RuleFor(command => command.Status).IsInEnum();
    }
}
