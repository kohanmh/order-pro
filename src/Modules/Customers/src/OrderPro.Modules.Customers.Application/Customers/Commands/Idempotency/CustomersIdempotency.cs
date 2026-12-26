using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.Idempotency;

internal static class CustomersIdempotency
{
    private const string Scope = "module";

    public static bool IsValidKey(string? key) => key?.Trim().Length is > 0 and <= 160;

    public static BusinessIdempotencyRequest Mutation(
        string operation, string key, object?[] fields, Guid? actor = null, Guid? eventId = null) =>
        new(new IdempotencyIdentity(operation, Scope, key),
            BusinessIdempotencyFingerprint.Compute([actor, .. fields.Select(Normalize)]),
            new IdempotencyIdentity("customers-mutation", Scope, key),
            // V1 omitted the explicit actor on the admin create commands. Keep looking up the key to block reuse.
            actor.HasValue
                ? null
                : [HistoricalFingerprint(fields, CultureInfo.CurrentCulture), HistoricalFingerprint(fields, CultureInfo.InvariantCulture)],
            eventId);

    public static Result<Guid> Replay(BusinessIdempotencyResult result) =>
        result is { Status: BusinessIdempotencyStatus.Replay, ResourceId: Guid id }
            ? Result.Success(id)
            : Result.Failure<Guid>(CustomerErrors.IdempotencyConflict);

    public static string HistoricalStoreFingerprint(string normalizedPayload) =>
        HistoricalFingerprint([normalizedPayload], CultureInfo.InvariantCulture);

    public static object? Normalize(object? value) => value switch
    {
        string text => text.Trim(),
        decimal amount => decimal.Parse(amount.ToString("G29", CultureInfo.InvariantCulture),
            NumberStyles.Float, CultureInfo.InvariantCulture),
        _ => value
    };

    // V1 used delimiter joining and the process culture for numeric fields.
    private static string HistoricalFingerprint(object?[] fields, CultureInfo culture) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('|', fields.Select(field =>
            (field is IFormattable formattable ? formattable.ToString(null, culture) : field?.ToString())?.Trim() ?? string.Empty)))));
}
