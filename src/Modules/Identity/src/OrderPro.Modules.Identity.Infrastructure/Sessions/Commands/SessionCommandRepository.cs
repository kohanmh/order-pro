using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Identity.Domain.Sessions;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Identity.Infrastructure.Database;

namespace OrderPro.Modules.Identity.Infrastructure.Sessions;

internal sealed class SessionCommandRepository(CommandRepositoryContext<IdentityDbContext> session) : GenericCommandRepository<Session, Guid, IdentityDbContext>(session), ISessionCommandRepository
{
    public override Task<Session?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<Session>(session => session.Id == id, cancellationToken);

    public Task<Session?> GetByRefreshTokenHashAsync(string refreshTokenHash, CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<Session>(session => session.RefreshTokenHash == refreshTokenHash, cancellationToken);

    public Task<Session?> GetByExternalSessionIdAsync(
        string externalSessionId,
        CancellationToken cancellationToken = default)
    {
        string value = externalSessionId.Trim();
        return FirstRelatedAsync<Session>(
            session => session.ExternalSessionId == value,
            cancellationToken);
    }

    public async Task<IReadOnlyList<Session>> ListActiveByUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default) =>
        await LoadAsync(session =>
                session.UserId == userId
                && (session.Status == SessionStatus.Active
                    || session.Status == SessionStatus.PendingDeviceValidation), cancellationToken);

    public async Task<IReadOnlyList<Session>> ListActiveByDeviceAsync(
        Guid deviceId,
        CancellationToken cancellationToken = default) =>
        await LoadAsync(session =>
                session.DeviceId == deviceId
                && (session.Status == SessionStatus.Active
                    || session.Status == SessionStatus.PendingDeviceValidation), cancellationToken);


}
