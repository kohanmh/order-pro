namespace OrderPro.Modules.Identity.Domain.Sessions;

public interface ISessionRepository
{
    Task<Session?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Session?> GetByRefreshTokenHashAsync(string refreshTokenHash, CancellationToken cancellationToken = default);

    Task<Session?> GetByExternalSessionIdAsync(
        string externalSessionId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Session>> ListActiveByUserAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Session>> ListActiveByDeviceAsync(Guid deviceId, CancellationToken cancellationToken = default);

    void Insert(Session session);

    void Delete(Session session);
}
