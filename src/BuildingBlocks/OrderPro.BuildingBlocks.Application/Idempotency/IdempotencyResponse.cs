using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.BuildingBlocks.Application.Idempotency;

// Explicit opt-in per operation: use a public, stable, non-sensitive snapshot DTO or an approved scalar/collection.
// Compile-time JSON metadata and historical readers belong to the response contract, not a persisted runtime type name.
public sealed class IdempotencyResponse<TResponse>
{
    private readonly IReadOnlyDictionary<int, Func<string, (TResponse? Value, string? Failure)>> historical;
    private readonly Func<TResponse, bool>? validate;
    private readonly Func<TResponse, TResponse, bool>? equivalent;
    private readonly IdempotencySnapshotStructure structure;

    public IdempotencyResponse(int version, JsonTypeInfo<TResponse> jsonTypeInfo)
    {
        ValidateType(jsonTypeInfo);
        ArgumentOutOfRangeException.ThrowIfLessThan(version, IdempotencyCompletion.FirstSnapshotVersion);
        Version = version;
        JsonTypeInfo = jsonTypeInfo;
        structure = new(jsonTypeInfo);
        historical = new Dictionary<int, Func<string, (TResponse?, string?)>>();
    }

    private IdempotencyResponse(IdempotencyResponse<TResponse> original,
        IReadOnlyDictionary<int, Func<string, (TResponse? Value, string? Failure)>> historical, Func<TResponse, bool>? validate,
        Func<TResponse, TResponse, bool>? equivalent)
    {
        Version = original.Version;
        JsonTypeInfo = original.JsonTypeInfo;
        structure = original.structure;
        this.historical = historical;
        this.validate = validate;
        this.equivalent = equivalent;
    }

    public int Version { get; }
    internal IEnumerable<int> Versions => historical.Keys.Append(Version);
    internal JsonTypeInfo<TResponse> JsonTypeInfo { get; }

    // A previous schema must be explicitly registered with safe typed metadata and a pure conversion.
    public IdempotencyResponse<TResponse> WithHistorical<TStored>(int version, JsonTypeInfo<TStored> jsonTypeInfo, Func<TStored, TResponse> upgrade)
    {
        ValidateType(jsonTypeInfo);
        ArgumentNullException.ThrowIfNull(upgrade);
        if (version < IdempotencyCompletion.FirstSnapshotVersion || version >= Version || historical.ContainsKey(version))
        {
            throw new ArgumentOutOfRangeException(nameof(version));
        }
        var historicalStructure = new IdempotencySnapshotStructure(jsonTypeInfo);
        var readers = new Dictionary<int, Func<string, (TResponse?, string?)>>(historical)
        {
            [version] = payload => Read(payload, jsonTypeInfo, historicalStructure, out TStored? stored) is null && stored is not null
                ? (upgrade(stored), null) : (default, "historical_snapshot_validation_failure")
        };
        return new(this, readers, validate, equivalent);
    }

    // Pure operation-specific invariants supplement (never replace) structural validation.
    public IdempotencyResponse<TResponse> WithValidation(Func<TResponse, bool> validator)
    {
        ArgumentNullException.ThrowIfNull(validator);
        return new(this, historical, validator, equivalent);
    }

    // Optional comparison for domain-specific semantics not visible in the JSON representation
    // (for example, a custom converter that canonicalizes distinct CLR values).
    public IdempotencyResponse<TResponse> WithRoundTripEquivalence(Func<TResponse, TResponse, bool> comparer)
    {
        ArgumentNullException.ThrowIfNull(comparer);
        return new(this, historical, validate, comparer);
    }

    internal string? ValidateValue(TResponse? value) => structure.ValidateValue(value)
        ?? (value is not null && validate?.Invoke(value) != false ? null : "snapshot_validation_failure");

    // New writes must be readable by the exact current contract before any receipt is completed.
    // Compare the emitted wire representation, not reference equality of DTOs or collections.
    // Existing receipts may have compatible historical formatting; do not compare their raw bytes.
    internal string? ValidateRoundTrip(TResponse original, string payload, out TResponse? restored)
    {
        string? failure = Read(payload, JsonTypeInfo, structure, out restored);
        if (failure is not null)
        {
            return failure;
        }
        if (restored is null || validate?.Invoke(restored) == false)
        {
            return "snapshot_validation_failure";
        }
        return string.Equals(payload, JsonSerializer.Serialize(restored, JsonTypeInfo), StringComparison.Ordinal)
            && equivalent?.Invoke(original, restored) != false ? null : "snapshot_roundtrip_mismatch";
    }

    // A value reconstructed from older storage must also satisfy the current snapshot contract.
    // The current write capacity is not a restriction on replay of an existing durable result.
    internal string? ValidateConvertedValue(TResponse value)
    {
        try
        {
            string? failure = ValidateValue(value);
            return failure ?? ValidateRoundTrip(value, JsonSerializer.Serialize(value, JsonTypeInfo), out _);
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            return "snapshot_invalid_structure";
        }
    }

    internal string? ReadSnapshot(int version, string payload, out TResponse? value)
    {
        value = default;
        if (version == Version)
        {
            string? failure = Read(payload, JsonTypeInfo, structure, out value);
            if (failure is not null)
            {
                return failure;
            }
        }
        else if (historical.TryGetValue(version, out Func<string, (TResponse? Value, string? Failure)>? reader))
        {
            // Validate conversion output through the current writer AND reader before returning it.
            // Never rewrite the stored historical payload or fall back to a new mutation.
            try
            {
                (value, string? failure) = reader(payload);
                return failure is not null || value is null || ValidateConvertedValue(value) is not null
                    ? "historical_snapshot_validation_failure" : null;
            }
            catch (Exception exception) when (exception is JsonException or NotSupportedException)
            {
                return "historical_snapshot_validation_failure";
            }
        }
        else
        {
            return "snapshot_unsupported_version";
        }
        return value is not null && validate?.Invoke(value) != false ? null : "snapshot_validation_failure";
    }

    private static string? Read<T>(string payload, JsonTypeInfo<T> info, IdempotencySnapshotStructure shape, out T? value)
    {
        value = default;
        try
        {
            string? failure = shape.Validate(payload);
            if (failure is not null)
            {
                return failure;
            }
            value = JsonSerializer.Deserialize(payload, info);
            return shape.ValidateValue(value);
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            return "snapshot_invalid_structure";
        }
    }

    private static void ValidateType<T>(JsonTypeInfo<T> typeInfo)
    {
        ArgumentNullException.ThrowIfNull(typeInfo);
        ValidateSnapshot(typeInfo, []);
        typeInfo.MakeReadOnly();
    }

    private static void ValidateSnapshot(JsonTypeInfo info, HashSet<Type> seen)
    {
        Type type = info.Type;
        if (!seen.Add(type))
        {
            return;
        }
        if (info.PolymorphismOptions is not null || IsForbidden(type))
        {
            throw new ArgumentException("Use an explicit non-polymorphic DTO, scalar or collection snapshot; not a domain entity or infrastructure object.");
        }
        foreach (JsonPropertyInfo property in info.Properties)
        {
            ValidateSnapshot(info.Options.GetTypeInfo(property.PropertyType), seen);
        }
        if (type.IsArray && type.GetElementType() is { } element)
        {
            ValidateSnapshot(info.Options.GetTypeInfo(element), seen);
        }
        foreach (Type argument in type.GenericTypeArguments)
        {
            ValidateSnapshot(info.Options.GetTypeInfo(argument), seen);
        }
    }

    private static bool IsForbidden(Type type)
    {
        if (type == typeof(object) || typeof(Exception).IsAssignableFrom(type) || typeof(IServiceProvider).IsAssignableFrom(type)
            || typeof(IQueryable).IsAssignableFrom(type))
        {
            return true;
        }
        for (Type? current = type; current is not null; current = current.BaseType)
        {
            if (current.IsGenericType && current.GetGenericTypeDefinition() == typeof(Entity<>)
                || current.FullName == "Microsoft.EntityFrameworkCore.DbContext")
            {
                return true;
            }
        }
        return false;
    }
}
