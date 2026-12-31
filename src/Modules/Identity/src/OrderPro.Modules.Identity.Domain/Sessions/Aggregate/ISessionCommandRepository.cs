using OrderPro.BuildingBlocks.Domain;
namespace OrderPro.Modules.Identity.Domain.Sessions;

public interface ISessionCommandRepository : IGenericCommandRepository<Session, Guid>
{

    Task<Session?> GetByRefreshTokenHashAsync(string refreshTokenHash, CancellationToken cancellationToken = default);

    Task<Session?> GetByExternalSessionIdAsync(
        string externalSessionId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Session>> ListActiveByUserAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Session>> ListActiveByDeviceAsync(Guid deviceId, CancellationToken cancellationToken = default);


}
