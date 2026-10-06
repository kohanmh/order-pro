using FluentValidation;

namespace OrderPro.Modules.Identity.Application.Roles.Commands.CreateRole;

internal sealed class CreateRoleCommandValidator : AbstractValidator<CreateRoleCommand>
{
    public CreateRoleCommandValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Role name is required.")
            .MaximumLength(250).WithMessage("Role name cannot exceed 250 characters.");

        RuleFor(x => x.Application)
            .IsInEnum().WithMessage("Application is required.");

        RuleFor(x => x.PermissionIds)
            .Must(ids => ids.All(id => id > 0))
            .When(x => x.PermissionIds != null && x.PermissionIds.Any())
            .WithMessage("All permission IDs must be greater than 0.");
    }
}