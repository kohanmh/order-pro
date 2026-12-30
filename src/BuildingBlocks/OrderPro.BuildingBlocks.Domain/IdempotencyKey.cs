using System.Diagnostics.CodeAnalysis;

namespace OrderPro.BuildingBlocks.Domain;

/// <summary>Canonical business idempotency key (UTF-16 storage units).</summary>
public sealed record IdempotencyKey
{
    public const int MaxLength = 160;

    private IdempotencyKey(string value) => Value = value;

    public string Value { get; }

    public static bool IsPresent(string? input) => !string.IsNullOrWhiteSpace(input);

    public static bool TryCreate(string? input, [NotNullWhen(true)] out IdempotencyKey? key)
    {
        if (TryNormalizeOptional(input, out string normalized) && IsPresent(normalized))
        {
            key = new(normalized);
            return true;
        }

        key = null;
        return false;
    }

    public static IdempotencyKey Create(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        return TryCreate(key, out IdempotencyKey? canonical)
            ? canonical
            : throw new ArgumentOutOfRangeException(nameof(key));
    }

    // Some historical domain-only ledger operations allowed an absent key.
    // They share normalization and the storage limit, but never construct a receipt identity.
    public static bool TryNormalizeOptional(string? input, out string normalized)
    {
        normalized = input?.Trim() ?? string.Empty;
        return normalized.Length <= MaxLength;
    }
}
