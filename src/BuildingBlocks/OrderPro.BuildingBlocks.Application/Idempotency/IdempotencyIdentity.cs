namespace OrderPro.BuildingBlocks.Application.Idempotency;

public sealed record IdempotencyIdentity
{
    public IdempotencyIdentity(string operationName, string scopeKey, string key)
    {
        OperationName = Normalize(operationName, 100, nameof(operationName));
        ScopeKey = Normalize(scopeKey, 160, nameof(scopeKey));
        Key = Normalize(key, 160, nameof(key));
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
