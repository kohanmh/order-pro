using FluentValidation;

namespace OrderPro.Modules.Identity.Application.Installations.Commands.TrackInstallation;

internal sealed class TrackInstallationCommandValidator : AbstractValidator<TrackInstallationCommand>
{
    public TrackInstallationCommandValidator()
    {
        RuleFor(command => command.UserId).NotEmpty();
        RuleFor(command => command.DeviceId).NotEmpty().MaximumLength(255);
    }
}
