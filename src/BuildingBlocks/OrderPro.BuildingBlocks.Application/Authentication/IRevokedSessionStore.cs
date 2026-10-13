namespace OrderPro.BuildingBlocks.Application.Authentication;

public interface IRevokedSessionStore
{
    Task RevokeSessionAsync(string sessionId, TimeSpan duration, CancellationToken cancellationToken = default);

    Task RevokeTokenAsync(string tokenId, TimeSpan duration, CancellationToken cancellationToken = default);

    Task<bool> IsSessionRevokedAsync(string sessionId, CancellationToken cancellationToken = default);

    Task<bool> IsTokenRevokedAsync(string tokenId, CancellationToken cancellationToken = default);
}
