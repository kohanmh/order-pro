namespace OrderPro.BuildingBlocks.Application.Authentication;

/// <summary>
/// OrderPro session gate used after Keycloak JWT signature validation.
/// Reads the Redis session bound at login (keyed by Keycloak <c>sid</c>).
/// </summary>
public interface ITokenSessionGate
{
    Task<TokenSessionEvaluation> EvaluateAsync(
        string? externalSessionId,
        CancellationToken cancellationToken = default);
}

public sealed record TokenSessionEvaluation(
    bool IsAllowed,
    string? FailureReason,
    Guid? SecurityStamp)
{
    public static TokenSessionEvaluation Allow(Guid securityStamp) =>
        new(true, null, securityStamp);

    public static TokenSessionEvaluation Deny(string reason) =>
        new(false, reason, null);
}
