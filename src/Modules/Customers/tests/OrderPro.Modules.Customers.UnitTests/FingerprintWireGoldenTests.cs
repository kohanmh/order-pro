using System.Globalization;
using OrderPro.BuildingBlocks.Application.Idempotency;

namespace OrderPro.Modules.Customers.UnitTests;

public sealed class FingerprintWireGoldenTests
{
    private static readonly Guid Id = new("11111111-2222-3333-4444-555555555555");
    private static readonly DateTime Date = new(2026, 12, 30, 8, 15, 0, DateTimeKind.Utc);

    private static object?[][] JsonInputs =>
    [
        [],
        [null],
        [""],
        ["  "],
        ["  abc  ", "سلام ۱۲۳", "é\u0301", "😀", "quote\"\\\n"],
        [Id, true, false, 42, -7, 12.3400m, Date, DayOfWeek.Wednesday],
        [12.34m],
        [12.3400m],
        ["first", "second"],
        ["second", "first"],
        [new object?[] { null, "  nested  ", new object?[] { 1, 2 } }, new List<int> { 3, 4 }]
    ];

    // Captured before modifying BusinessIdempotencyFingerprint, including exact JSON escaping.
    private static readonly string[] JsonGolden =
    [
        "v2:T1PNoYwrqgwDVLtfmj7L5e0Sq02OEbqHPC8RFhICuUU=|4f53cda18c2baa0c0354bb5f9a3ecbe5ed12ab4d8e11ba873c2f11161202b945",
        "v2:HY/GzrH5TGMm1tVIPSWPyy4XnphpMlskXRBcIhm/af0=|1d8fc6ceb1f94c6326d6d5483d258fcb2e179e9869325b245d105c2219bf69fd",
        "v2:BVU530oLgExYyvRsDNKUGvENZME5Xd2OULX1XZRYQeY=|055539df4a0b804c58caf46c0cd2941af10d64c1395ddd8e50b5f55d945841e6",
        "v2:/b+yQ3V0+LSu8RA5YnkNIQkF2LeKtGgajBy57bb4f8I=|fdbfb2437574f8b4aef1103962790d210905d8b78ab4681a8c1cb9edb6f87fc2",
        "v2:+jG/YsfPBeiJQOgnLUN+YZ3G5OgkQjx88+CURd2F74I=|fa31bf62c7cf05e88940e8272d437e619dc6e4e824423c7cf3e09445dd85ef82",
        "v2:qLbv4B5aJM8yMn45mkh8QxzEmeynyqzQl8ssO05MMDE=|a8b6efe01e5a24cf32327e399a487c431cc499eca7caacd097cb2c3b4e4c3031",
        "v2:r01+5wKK3d1UxEMVSrJLjI4gVScS8Kmf74hxwAO2O7k=|af4d7ee7028adddd54c443154ab24b8c8e20552712f0a99fef8871c003b63bb9",
        "v2:FOfVO5jnVlRycqfqByvt68x+eQxGhg8xrxaYkgWXc1M=|14e7d53b98e756547272a7ea072bedebcc7e790c46860f31af16989205977353",
        "v2:9coxkJn2t3e3JRfrH9bEDV/UX0Os2GwM5oeu17inoPk=|f5ca319099f6b777b72517eb1fd6c40d5fd45f43acd86c0ce687aed7b8a7a0f9",
        "v2:8Y/hq/6spu7HTLb1VQVDuElYsk7pDYos+La/vYandek=|f18fe1abfeaca6eec74cb6f5550543b84958b24ee90d8a2cf8b6bfbd86a775e9",
        "v2:nMrhnG8PJYjMVHRSpyp4NrSmoNsNsVecU8egBQohIv4=|9ccae19c6f0f2588cc547452a72a7836b4a6a0db0db1579c53c7a0050a2122fe"
    ];

    [Fact]
    public void All_JSON_generation_paths_match_pre_refactor_wire_values()
    {
        object?[][] inputs = JsonInputs;
        Assert.Equal(JsonGolden.Length, inputs.Length);
        for (int i = 0; i < inputs.Length; i++)
        {
            string[] expected = JsonGolden[i].Split('|');
            VersionedBusinessFingerprint fingerprint = BusinessIdempotencyFingerprint.UpgradeUntaggedJson(inputs[i]);
            Assert.Equal(expected[0], fingerprint.Current);
            Assert.Equal(expected[1], fingerprint.Previous);
            Assert.Equal(expected[0], BusinessIdempotencyFingerprint.ComputeVersion2(inputs[i]));
            Assert.Equal(expected[1], BusinessIdempotencyFingerprint.Compute(inputs[i]));
            Assert.True(fingerprint.IsValid);
        }
    }

    [Theory]
    [InlineData("en-US", "88EBBD3A7FF5D1B3D26C37E64713AE5BF7B13BB99EE794F0866FD20AC5373D8C", "88ebbd3a7ff5d1b3d26c37e64713ae5bf7b13bb99ee794f0866fd20ac5373d8c")]
    [InlineData("fr-FR", "87ABD0E20B9680C43D7A7621A6EE3CAADDF846D2D3FD3728E2694B19BA98AF39", "87abd0e20b9680c43d7a7621a6ee3caaddf846d2d3fd3728e2694b19ba98af39")]
    public void Delimited_upgrade_preserves_independent_legacy_digest(string culture, string upper, string lower)
    {
        CultureInfo before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
            object?[] legacy = ["  a|b  ", null, 12.3400m, Id, true, "سلام", Date];
            VersionedBusinessFingerprint upgraded = BusinessIdempotencyFingerprint.UpgradeDelimitedV1(true, legacy);
            VersionedBusinessFingerprint separate = BusinessIdempotencyFingerprint.UpgradeDelimitedV1(false, [new object?[] { null, "  a|b  ", 12.3400m }], legacy);
            Assert.Equal("v2:fEE5jFUTiGlziYsnfSoeNFmUkglIfKaPUqAoiE4BlHg=", upgraded.Current);
            Assert.Equal(upper, upgraded.Previous);
            Assert.Equal("v2:w8FrWfhzB5rTpPr+q9z2Ogy/s9Tz26X61SZwu9r8C7o=", separate.Current);
            Assert.Equal(lower, separate.Previous);
            Assert.Equal(lower, BusinessIdempotencyFingerprint.ComputeLegacyDelimitedV1(false, null, legacy));
            Assert.Equal("b5da8ac49e8e63078e86cc75193da85578afdf9fe66da1f425b9f3954a748e2a",
                BusinessIdempotencyFingerprint.ComputeLegacyDelimitedV1(false, CultureInfo.InvariantCulture, legacy));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public void Exact_matching_uses_only_explicit_ordinal_candidates()
    {
        string[] pair = JsonGolden[5].Split('|');
        string current = pair[0], previous = pair[1];
        var versioned = new VersionedBusinessFingerprint(current, previous);
        Assert.True(versioned.Matches(current));
        Assert.True(versioned.Matches(previous));
        Assert.False(versioned.Matches(previous.ToUpperInvariant()));
        Assert.False(versioned.Matches(" " + current));
        Assert.False(BusinessIdempotencyFingerprint.MatchesApproved(previous, current));
        Assert.True(BusinessIdempotencyFingerprint.MatchesApproved(previous, current, [previous]));
        Assert.False(BusinessIdempotencyFingerprint.MatchesAny(previous, null));
        Assert.False(BusinessIdempotencyFingerprint.MatchesAny(previous, []));
        Assert.True(BusinessIdempotencyFingerprint.MatchesAny(previous, [previous]));
        Assert.False(BusinessIdempotencyFingerprint.MatchesAny(previous.ToUpperInvariant(), [previous]));
        Assert.False(BusinessIdempotencyFingerprint.MatchesExact(null, current));
    }

    [Fact]
    public void Unsupported_and_malformed_representations_are_not_new_write_or_historical_candidates()
    {
        string[] pair = JsonGolden[5].Split('|');
        string current = pair[0], previous = pair[1];
        string unknown = "v9:" + current[3..];
        Assert.True(BusinessIdempotencyFingerprint.IsVersion2(current));
        Assert.False(BusinessIdempotencyFingerprint.IsVersion2(previous));
        Assert.True(BusinessIdempotencyFingerprint.IsPreviousDigest(previous.ToUpperInvariant()));
        Assert.True(BusinessIdempotencyFingerprint.IsPreviousDigest(current));
        foreach (string? invalid in new[] { null, "", " ", " " + current, current + " ", current[3..], unknown, "V2:" + current[3..], current[..46], current + "a", "v2:" + new string('!', 44), new string('z', 64), previous[..63], previous + "a" })
        {
            Assert.False(BusinessIdempotencyFingerprint.IsVersion2(invalid));
            Assert.False(BusinessIdempotencyFingerprint.IsPreviousDigest(invalid));
            Assert.False(BusinessIdempotencyFingerprint.MatchesApproved(invalid, current, [previous]));
        }
    }
}