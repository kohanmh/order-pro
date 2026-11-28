using OrderPro.Modules.Identity.Domain.Sessions;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Identity.Infrastructure.Database;

namespace OrderPro.Modules.Identity.Infrastructure.Sessions;

internal sealed class SessionRepository(IdentityDbContext context) : ISessionRepository
{
    public Task<Session?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Sessions.FirstOrDefaultAsync(session => session.Id == id, cancellationToken);

    public Task<Session?> GetByRefreshTokenHashAsync(string refreshTokenHash, CancellationToken cancellationToken = default) =>
        context.Sessions.FirstOrDefaultAsync(session => session.RefreshTokenHash == refreshTokenHash, cancellationToken);

    public Task<Session?> GetByExternalSessionIdAsync(
        string externalSessionId,
        CancellationToken cancellationToken = default)
    {
        string value = externalSessionId.Trim();
        return context.Sessions.FirstOrDefaultAsync(
            session => session.ExternalSessionId == value,
            cancellationToken);
    }

    public async Task<IReadOnlyList<Session>> ListActiveByUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default) =>
        await context.Sessions
            .Where(session =>
                session.UserId == userId
                && (session.Status == SessionStatus.Active
                    || session.Status == SessionStatus.PendingDeviceValidation))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Session>> ListActiveByDeviceAsync(
        Guid deviceId,
        CancellationToken cancellationToken = default) =>
        await context.Sessions
            .Where(session =>
                session.DeviceId == deviceId
                && (session.Status == SessionStatus.Active
                    || session.Status == SessionStatus.PendingDeviceValidation))
            .ToListAsync(cancellationToken);

    public void Insert(Session session) => context.Sessions.Add(session);

    public void Delete(Session session) => context.Sessions.Remove(session);
}
