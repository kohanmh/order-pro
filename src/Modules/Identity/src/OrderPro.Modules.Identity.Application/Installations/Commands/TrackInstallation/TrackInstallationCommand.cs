using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Identity.Domain.Installations;

namespace OrderPro.Modules.Identity.Application.Installations.Commands.TrackInstallation;

public sealed record TrackInstallationCommand(
    Guid UserId,
    string DeviceId,
    string? Platform,
    string? UserAgent) : ICommand;
