using System.Globalization;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Customers.Application.Abstractions.Data;

namespace OrderPro.Modules.Customers.Application.Abstractions.Idempotency;

// Explicit persisted names; never CLR type names. The ordered projection is compatibility-only and private.
internal static partial class CustomersOperations
{
    internal const string AdjustCustomerCreditName = "customers.adjust-credit";
    private const string ConsumeStoreVerificationName = "customers.consume-store-verification";
    private const string CreateCustomerName = "customers.create-customer";
    private const string CreateMyStoreName = "customers.create-my-store";
    private const string CreateStoreName = "customers.create-store";
    private const string MapStoreVendorBranchName = "customers.map-store-vendor-branch";
    private const string RegisterUnverifiedCustomerName = "customers.register-unverified-customer";
    private const string SetCustomerCreditLimitName = "customers.set-credit-limit";
    private const string UpdateCustomerName = "customers.update-customer";
    private const string UpdateStoreName = "customers.update-store";

    private static IdempotencyOperation<CustomersWriteModule> Mutation(
        string operation, string key, object?[] fields, Guid? actor = null, Guid? eventId = null)
    {
        VersionedBusinessFingerprint fingerprint = BusinessIdempotencyFingerprint.UpgradeUntaggedJson(
            [actor, .. fields.Select(BusinessIdempotencyFingerprint.NormalizePreservingNull)]);
        return new(operation, key, fingerprint,
            IdempotencyKey.TryCreate(key, out IdempotencyKey? canonical) ? new IdempotencyIdentity("customers-mutation", CustomersIdempotencyPolicy.ModuleScope, canonical.Value) : null,
            // Actor-less legacy admin-create keys are inspected but cannot prove ownership.
            actor.HasValue ? null : [HistoricalFingerprint(fields, CultureInfo.CurrentCulture), HistoricalFingerprint(fields, CultureInfo.InvariantCulture)],
            eventId);
    }

    private static string HistoricalFingerprint(object?[] fields, CultureInfo culture) =>
        BusinessIdempotencyFingerprint.ComputeLegacyDelimitedV1(false, culture, fields);
}
