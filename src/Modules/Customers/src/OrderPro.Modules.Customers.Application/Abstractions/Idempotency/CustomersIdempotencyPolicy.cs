using System.Globalization;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Application.Abstractions.Idempotency;

internal sealed class CustomersIdempotencyPolicy : IIdempotencyPolicy<CustomersWriteModule>
{
    private const string Scope = "module";

    public Error KeyRequired => CustomerErrors.IdempotencyKeyRequired;

    public Error Conflict(string operationName) => operationName == "customers.adjust-credit"
        ? CustomerErrors.CreditIdempotencyConflict : CustomerErrors.IdempotencyConflict;

    public IdempotencyIdentity CreateIdentity(string operationName, string key) => new(operationName, Scope, key);

    public static IdempotencyOperation Mutation(
        string operation, string key, object?[] fields, Guid? actor = null, Guid? eventId = null)
    {
        VersionedBusinessFingerprint fingerprint = BusinessIdempotencyFingerprint.UpgradeUntaggedJson([actor, .. fields.Select(Normalize)]);
        return new(operation, key, fingerprint,
            new IdempotencyIdentity("customers-mutation", Scope, key),
            // V1 omitted the explicit actor on the admin create commands. Keep looking up the key to block reuse.
            actor.HasValue
                ? null
                : [HistoricalFingerprint(fields, CultureInfo.CurrentCulture), HistoricalFingerprint(fields, CultureInfo.InvariantCulture)],
            eventId);
    }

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
        BusinessIdempotencyFingerprint.ComputeLegacyDelimitedV1(false, culture, fields);
}
