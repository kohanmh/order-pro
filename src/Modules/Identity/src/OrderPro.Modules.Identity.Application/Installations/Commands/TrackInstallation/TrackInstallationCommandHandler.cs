using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Domain.Installations;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.Repositories;

namespace OrderPro.Modules.Identity.Application.Installations.Commands.TrackInstallation;

internal sealed class TrackInstallationCommandHandler(
    IUserRepository users,
    IAppInstallationRepository installations,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<TrackInstallationCommand>
{
    public async Task<Result> Handle(TrackInstallationCommand request, CancellationToken cancellationToken)
    {
        User? user = await users.GetAsync(request.UserId, cancellationToken);
        if (user is null)
        {
            return Result.Failure(UserErrors.NotFound(request.UserId));
        }

        string deviceId = request.DeviceId.Trim();
        AppInstallation? existing = await installations.GetAsync(request.UserId, deviceId, cancellationToken);
        if (existing is null)
        {
            installations.Insert(AppInstallation.Create(
                request.UserId,
                deviceId,
                request.Platform,
                request.UserAgent,
                clock.UtcNow));
        }
        else
        {
            existing.Touch(request.Platform, request.UserAgent, clock.UtcNow);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
