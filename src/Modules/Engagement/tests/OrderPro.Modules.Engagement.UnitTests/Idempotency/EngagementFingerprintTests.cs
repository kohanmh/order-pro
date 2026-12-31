using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Engagement.UnitTests.Idempotency;

public sealed class EngagementFingerprintTests
{
    [Fact]
    public void Historical_delimited_digest_and_versioned_reference_preserve_exact_equivalence()
    {
        const string oldDigest = "e81cc1d00778467a04a0c580b50548022529c38403bac905e9b63c752b8463e2";
        const string currentDigest = "v2:FBDHRICVPaPhbbkQLJ71qz+jGLaTIF1bIvnQZ/QYaOM=";
        Assert.Equal(oldDigest, IdempotencyFingerprint.Compute("  fixture  ", null, "ایران", "x|y"));
        Assert.Equal(oldDigest, IdempotencyFingerprint.Compute("fixture", "", "ایران", "x", "y"));
        Assert.Equal(oldDigest, EngagementLedgerFingerprint.HistoricalPayload("fixture||ایران|x|y"));
        Assert.Equal(currentDigest, BusinessIdempotencyFingerprint.ComputeVersion2(oldDigest));
        Assert.False(BusinessIdempotencyFingerprint.MatchesExact(oldDigest.ToUpperInvariant(), oldDigest));
    }
}
