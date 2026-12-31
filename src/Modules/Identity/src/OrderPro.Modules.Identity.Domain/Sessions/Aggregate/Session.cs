using OrderPro.Modules.Identity.Domain.Devices;
namespace OrderPro.Modules.Identity.Domain.Sessions;

public sealed class Session : Entity<Guid>
{
    private Session()
    {
    }
    private Session(
            Guid id,
            Guid userId,
            ClientType clientType,
            AppClient appClient,
            string refreshTokenHash,
            DateTime refreshTokenExpiresAt,
            DateTime sessionExpiresAt,
            DateTime now,
            string? ipAddress,
            string? userAgent,
            string? externalSessionId,
            Guid? customerId,
            Guid? storeId) : base(id)
    {
        UserId = userId;
        ClientType = clientType;
        AppClient = appClient;
        CustomerId = NormalizeOptionalId(customerId);
        StoreId = NormalizeOptionalId(storeId);
        Status = SessionStatus.PendingDeviceValidation;
        CreatedAt = now;
        LastActivityAt = now;
        ExpiresAt = sessionExpiresAt;
        RefreshTokenHash = refreshTokenHash.Trim();
        RefreshTokenExpiresAt = refreshTokenExpiresAt;
        RefreshTokenCreatedAt = now;
        ExternalSessionId = TrimTo(externalSessionId, 64);
        IpAddress = TrimTo(ipAddress, 45);
        UserAgent = string.IsNullOrWhiteSpace(userAgent) ? null : userAgent.Trim();
    }
    public Guid UserId { get; private set; }
    public Guid? DeviceId { get; private set; }
    public ClientType ClientType { get; private set; }
    public AppClient AppClient { get; private set; }
    public Guid? CustomerId { get; private set; }
    public Guid? StoreId { get; private set; }
    public SessionStatus Status { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? LastActivityAt { get; private set; }
    public DateTime ExpiresAt { get; private set; }
    public DateTime? RevokedAt { get; private set; }
    public SessionRevocationReason? RevocationReason { get; private set; }
    public string RefreshTokenHash { get; private set; } = string.Empty;
    public DateTime RefreshTokenExpiresAt { get; private set; }
    public DateTime RefreshTokenCreatedAt { get; private set; }
    public DateTime? RefreshTokenRotatedAt { get; private set; }
    /// <summary>Keycloak session id (<c>sid</c> / <c>session_state</c>).</summary>
    public string? ExternalSessionId { get; private set; }
    public string? IpAddress { get; private set; }
    public string? UserAgent { get; private set; }

    public static Result<Session> Start(
        Guid userId,
        ClientType clientType,
        AppClient appClient,
        string refreshTokenHash,
        DateTime refreshTokenExpiresAt,
        DateTime sessionExpiresAt,
        DateTime now,
        string? ipAddress = null,
        string? userAgent = null,
        string? externalSessionId = null,
        Guid? customerId = null,
        Guid? storeId = null)
    {
        if (userId == Guid.Empty
            || !Enum.IsDefined(clientType)
            || !Enum.IsDefined(appClient)
            || string.IsNullOrWhiteSpace(refreshTokenHash)
            || refreshTokenExpiresAt <= now
            || sessionExpiresAt <= now)
        {
            return Result.Failure<Session>(SessionErrors.InvalidStart);
        }

        string hash = refreshTokenHash.Trim();
        if (hash.Length > 128)
        {
            return Result.Failure<Session>(SessionErrors.InvalidStart);
        }

        var session = new Session(
            Guid.NewGuid(),
            userId,
            clientType,
            appClient,
            hash,
            refreshTokenExpiresAt,
            sessionExpiresAt,
            now,
            ipAddress,
            userAgent,
            externalSessionId,
            customerId,
            storeId);

        return Result.Success(session);
    }

    public void SetBusinessContext(Guid? customerId, Guid? storeId, DateTime now)
    {
        CustomerId = NormalizeOptionalId(customerId);
        StoreId = NormalizeOptionalId(storeId);
        LastActivityAt = now;
    }

    public Result BindDevice(Guid deviceId, DateTime now)
    {
        if (deviceId == Guid.Empty)
        {
            return Result.Failure(DeviceErrors.InvalidIdentity);
        }

        if (Status is SessionStatus.Revoked or SessionStatus.Expired)
        {
            return Result.Failure(SessionErrors.NotActive);
        }

        DeviceId = deviceId;
        Status = SessionStatus.Active;
        LastActivityAt = now;
        return Result.Success();
    }

    public Result RotateRefreshToken(string refreshTokenHash, DateTime refreshTokenExpiresAt, DateTime now)
    {
        if (Status != SessionStatus.Active && Status != SessionStatus.PendingDeviceValidation)
        {
            return Result.Failure(SessionErrors.NotActive);
        }

        if (string.IsNullOrWhiteSpace(refreshTokenHash) || refreshTokenExpiresAt <= now)
        {
            return Result.Failure(SessionErrors.InvalidStart);
        }

        string hash = refreshTokenHash.Trim();
        if (hash.Length > 128)
        {
            return Result.Failure(SessionErrors.InvalidStart);
        }

        RefreshTokenHash = hash;
        RefreshTokenExpiresAt = refreshTokenExpiresAt;
        RefreshTokenRotatedAt = now;
        ExpiresAt = refreshTokenExpiresAt;
        LastActivityAt = now;
        return Result.Success();
    }

    public void Revoke(SessionRevocationReason reason, DateTime now)
    {
        if (Status == SessionStatus.Revoked)
        {
            return;
        }

        Status = SessionStatus.Revoked;
        RevokedAt = now;
        RevocationReason = reason;
        LastActivityAt = now;
    }

    public void MarkExpired(DateTime now)
    {
        if (Status is SessionStatus.Revoked or SessionStatus.Expired)
        {
            return;
        }

        Status = SessionStatus.Expired;
        LastActivityAt = now;
    }

    private static Guid? NormalizeOptionalId(Guid? value) =>
        value is Guid id && id != Guid.Empty ? id : null;

    private static string? TrimTo(string? value, int max)
    {
        string text = (value ?? string.Empty).Trim();
        if (text.Length == 0)
        {
            return null;
        }

        return text.Length <= max ? text : text[..max];
    }
}
