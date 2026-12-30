using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.BuildingBlocks.Application.Idempotency;

public sealed record IdempotencyIdentity
{
    public const int MaxOperationLength = 100;
    public const int MaxScopeLength = 160;
    public const int MaxKeyLength = IdempotencyKey.MaxLength;
    public IdempotencyIdentity(string operationName, string scopeKey, string key)
    {
        OperationName = Normalize(operationName, MaxOperationLength, nameof(operationName));
        ScopeKey = Normalize(scopeKey, MaxScopeLength, nameof(scopeKey));
        Key = IdempotencyKey.Create(key).Value;
    }

    public string OperationName { get; }
    public string ScopeKey { get; }
    public string Key { get; }

    private static string Normalize(string value, int limit, string parameter)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        string normalized = value.Trim();
        return normalized.Length <= limit
            ? normalized
            : throw new ArgumentOutOfRangeException(parameter);
    }
}
