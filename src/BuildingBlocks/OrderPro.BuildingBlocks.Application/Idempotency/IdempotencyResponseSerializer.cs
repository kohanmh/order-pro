using System.Text.Json;

namespace OrderPro.BuildingBlocks.Application.Idempotency;

internal static class IdempotencyResponseSerializer
{
    internal static IdempotencyCompletion Serialize<TResponse>(IdempotencyResponse<TResponse> response, TResponse value, DateTime completedUtc, Guid? resourceId, Action<string> record, int limit, string strategy, out TResponse? restored)
    {
        if (response.ValidateValue(value) is { } validationFailure)
        {
            record(validationFailure);
            throw new InvalidOperationException("A completed snapshot must contain a valid response.");
        }
        IdempotencyCompletion completion;
        string? failure;
        try
        {
            string payload = JsonSerializer.Serialize(value, response.JsonTypeInfo);
            IdempotencyPayloadPolicy.EnsureFits(payload, limit, strategy, record);
            completion = IdempotencyCompletion.ForSnapshot(payload, response.Version, completedUtc, resourceId);
            failure = response.ValidateRoundTrip(value, payload, out restored);
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            record("serialization_failure");
            throw;
        }
        if (failure is not null)
        {
            record(failure);
            throw new InvalidOperationException("A completed snapshot cannot be replayed by its declared response contract.");
        }
        return completion;
    }

    internal static string? Deserialize<TResponse>(IdempotencyResponse<TResponse> response, BusinessIdempotencyResult result, out TResponse? value)
    {
        value = default;
        if (result.Status != BusinessIdempotencyStatus.Replay
            || !IdempotencyCompletion.HasEvidence(result.ResourceId, result.Payload, result.ResultVersion)
            || result.ResultVersion < IdempotencyCompletion.FirstSnapshotVersion || result.Payload is null)
        {
            return "snapshot_invalid_structure";
        }
        return response.ReadSnapshot(result.ResultVersion, result.Payload, out value);
    }
}
