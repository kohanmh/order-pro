using FluentValidation;

namespace OrderPro.Modules.Identity.Application.Users.Commands.AssignRoles;

internal sealed class AssignRolesToUserCommandValidator : AbstractValidator<AssignRolesToUserCommand>
{
    public AssignRolesToUserCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty().WithMessage("UserId is required.");

        RuleFor(x => x.RoleIds)
            .NotEmpty().WithMessage("At least one role must be specified.")
            .Must(ids => ids.Distinct().Count() == ids.Count)
            .WithMessage("Role IDs must be unique.");
    }
}