using OrderPro.BuildingBlocks.Application.Idempotency;

namespace OrderPro.Modules.Finance.Application.Abstractions.Idempotency;

internal static class FinanceFingerprint
{
    public static string Compute(object value) => BusinessIdempotencyFingerprint.ComputeLegacyJsonValue(value, upperCase: true);
    public static string ComputeLower(object value) => BusinessIdempotencyFingerprint.ComputeLegacyJsonValue(value, upperCase: false);
}
