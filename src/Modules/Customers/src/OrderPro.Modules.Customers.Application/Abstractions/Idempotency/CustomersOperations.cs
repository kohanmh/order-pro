using System.Globalization;
using OrderPro.BuildingBlocks.Application.Idempotency;

namespace OrderPro.Modules.Customers.Application.Abstractions.Idempotency;

// Stable persisted names and module-owned payload/actor compatibility; never CLR handler names.
internal static class CustomersOperations
{
    private const string Scope = "module";

    internal const string AdjustCustomerCredit = "customers.adjust-credit";
    internal const string ConsumeStoreVerification = "customers.consume-store-verification";
    internal const string CreateCustomer = "customers.create-customer";
    internal const string CreateMyStore = "customers.create-my-store";
    internal const string CreateStore = "customers.create-store";
    internal const string MapStoreVendorBranch = "customers.map-store-vendor-branch";
    internal const string RegisterUnverifiedCustomer = "customers.register-unverified-customer";
    internal const string SetCustomerCreditLimit = "customers.set-credit-limit";
    internal const string UpdateCustomer = "customers.update-customer";
    internal const string UpdateStore = "customers.update-store";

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

    public static object? Normalize(object? value) => BusinessIdempotencyFingerprint.NormalizePreservingNull(value);

    // V1 used delimiter joining and the process culture for numeric fields.
    private static string HistoricalFingerprint(object?[] fields, CultureInfo culture) =>
        BusinessIdempotencyFingerprint.ComputeLegacyDelimitedV1(false, culture, fields);
}
