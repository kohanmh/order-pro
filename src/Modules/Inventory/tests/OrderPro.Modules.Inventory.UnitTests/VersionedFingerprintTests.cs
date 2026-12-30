using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using OrderPro.BuildingBlocks.Application.Idempotency;

namespace OrderPro.Modules.Inventory.UnitTests;

public sealed class VersionedFingerprintTests
{
    [Fact]
    public void Legacy_digest_is_exact_and_new_digest_is_tagged_and_case_independent()
    {
        object?[] values = [" name ", null, "A|B"];
        byte[] expected = SHA256.HashData(Encoding.UTF8.GetBytes("name||A|B"));
        VersionedBusinessFingerprint upper = BusinessIdempotencyFingerprint.UpgradeDelimitedV1(true, values);
        VersionedBusinessFingerprint lower = BusinessIdempotencyFingerprint.UpgradeDelimitedV1(false, values);
        Assert.Equal(Convert.ToHexString(expected), upper.Previous);
        Assert.Equal(Convert.ToHexStringLower(expected), lower.Previous);
        Assert.Equal(upper.Current, lower.Current);
        Assert.StartsWith("v2:", upper.Current, StringComparison.Ordinal);
        Assert.True(upper.IsValid);
        Assert.True(upper.Matches(upper.Previous));
        Assert.True(upper.Matches(upper.Current));
        Assert.False(upper.Matches(lower.Previous));
    }

    [Fact]
    public void Untagged_json_upgrade_preserves_exact_bytes_and_scope()
    {
        object?[] fields = [Guid.Parse("11111111-2222-3333-4444-555555555555"), "Example", null];
        VersionedBusinessFingerprint fingerprint = BusinessIdempotencyFingerprint.UpgradeUntaggedJson(fields);
        Assert.Equal(BusinessIdempotencyFingerprint.Compute(fields), fingerprint.Previous);
        Assert.Equal(BusinessIdempotencyFingerprint.ComputeVersion2(fields), fingerprint.Current);
        Assert.True(fingerprint.Matches(fingerprint.Previous));
        Assert.False(fingerprint.Matches(BusinessIdempotencyFingerprint.UpgradeUntaggedJson(Guid.NewGuid(), "Example", null).Current));
    }

    [Fact]
    public void Current_digest_distinguishes_legacy_delimiter_collisions_and_normalizes_decimal_and_trim()
    {
        VersionedBusinessFingerprint first = BusinessIdempotencyFingerprint.UpgradeDelimitedV1(true, "A|B", "C");
        VersionedBusinessFingerprint second = BusinessIdempotencyFingerprint.UpgradeDelimitedV1(true, "A", "B|C");
        Assert.Equal(first.Previous, second.Previous);
        Assert.NotEqual(first.Current, second.Current);
        Assert.False(first.Matches(second.Current));
        Assert.Equal(BusinessIdempotencyFingerprint.UpgradeDelimitedV1(true, " A ", 1.00m).Current,
            BusinessIdempotencyFingerprint.UpgradeDelimitedV1(true, "A", 1m).Current);
    }

    [Fact]
    public void Current_digest_is_culture_independent_and_structured_lists_are_not_joined()
    {
        CultureInfo original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
            VersionedBusinessFingerprint first = BusinessIdempotencyFingerprint.UpgradeDelimitedV1(true,
                [new object?[][] { [1.25m, "a:b"], [2m, "c"] }], ["v1", "1.25:a:b;2:c"]);
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            VersionedBusinessFingerprint same = BusinessIdempotencyFingerprint.UpgradeDelimitedV1(true,
                [new object?[][] { [1.25m, "a:b"], [2m, "c"] }], ["v1", "1,25:a:b;2:c"]);
            Assert.Equal(first.Current, same.Current);
            Assert.NotEqual(first.Previous, same.Previous);
            VersionedBusinessFingerprint changed = BusinessIdempotencyFingerprint.UpgradeDelimitedV1(true,
                [new object?[][] { [1.25m, "a"], [2m, "b:c"] }], ["v1", "different"]);
            Assert.NotEqual(first.Current, changed.Current);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }
}
