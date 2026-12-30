using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.UnitTests;

public sealed class IdempotencyTechnicalConstraintTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(99)]
    [InlineData(100)]
    public void Operation_name_boundary_preserves_normalized_value(int count)
    {
        string value = new('x', count);
        Assert.Equal(value, new IdempotencyIdentity(" " + value + " ", "scope", "key").OperationName);
        Assert.Throws<ArgumentOutOfRangeException>(() => new IdempotencyIdentity(new string('x', 101), "scope", "key"));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(159)]
    [InlineData(160)]
    public void Scope_boundary_preserves_independent_normalized_value(int count)
    {
        string value = new('x', count);
        Assert.Equal(value, new IdempotencyIdentity("operation", " " + value + " ", "key").ScopeKey);
        Assert.Throws<ArgumentOutOfRangeException>(() => new IdempotencyIdentity("operation", new string('x', 161), "key"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t\u2003")]
    public void Operation_and_scope_reject_missing(string? input)
    {
        Assert.ThrowsAny<ArgumentException>(() => new IdempotencyIdentity(input!, "scope", "key"));
        Assert.ThrowsAny<ArgumentException>(() => new IdempotencyIdentity("operation", input!, "key"));
    }

    [Fact]
    public void Identity_limits_are_independent_UTF16_constraints()
    {
        Assert.Equal(100, IdempotencyIdentity.MaxOperationLength);
        Assert.Equal(160, IdempotencyIdentity.MaxScopeLength);
        Assert.Equal(160, IdempotencyKey.MaxLength);
        Assert.Equal(IdempotencyKey.MaxLength, IdempotencyIdentity.MaxKeyLength);
        string operation = string.Concat(Enumerable.Repeat("😀", 50));
        string scope = string.Concat(Enumerable.Repeat("😀", 80));
        Assert.Equal(operation, new IdempotencyIdentity(operation, scope, "key").OperationName);
        Assert.Equal(scope, new IdempotencyIdentity(operation, scope, "key").ScopeKey);
        Assert.Throws<ArgumentOutOfRangeException>(() => new IdempotencyIdentity(operation + "x", scope, "key"));
        Assert.Throws<ArgumentOutOfRangeException>(() => new IdempotencyIdentity(operation, scope + "x", "key"));
    }

    [Fact]
    public void Physical_fingerprint_capacity_and_exact_wire_forms_are_distinct()
    {
        Assert.Equal(64, IdempotencyFingerprintCapacity.MaxLength);
        Assert.Equal(IdempotencyFingerprintCapacity.MaxLength, BusinessIdempotencyFingerprint.MaxLength);
        foreach (int length in new[] { 1, 63, 64 })
        {
            // The raw legacy persistence API has never required a digest format.
            IdempotencyFingerprintCapacity.Validate(new string('x', length));
        }
        IdempotencyFingerprintCapacity.Validate(" " + new string('x', 62) + " ");
        Assert.Throws<ArgumentOutOfRangeException>(() => IdempotencyFingerprintCapacity.Validate(new string('x', 65)));
        Assert.ThrowsAny<ArgumentException>(() => IdempotencyFingerprintCapacity.Validate(null!));
        Assert.ThrowsAny<ArgumentException>(() => IdempotencyFingerprintCapacity.Validate(""));
        Assert.ThrowsAny<ArgumentException>(() => IdempotencyFingerprintCapacity.Validate(" \t "));

        string current = BusinessIdempotencyFingerprint.ComputeVersion2("fixture", 42);
        string previous = BusinessIdempotencyFingerprint.Compute("fixture", 42);
        Assert.Equal(47, current.Length);
        Assert.Equal(64, previous.Length);
        IdempotencyFingerprintCapacity.Validate(current);
        IdempotencyFingerprintCapacity.Validate(previous);
        Assert.True(new VersionedBusinessFingerprint(current, previous).IsValid);
        Assert.True(new VersionedBusinessFingerprint(current, previous.ToUpperInvariant()).IsValid);
        Assert.True(BusinessIdempotencyFingerprint.IsPreviousDigest(current));
        Assert.True(BusinessIdempotencyFingerprint.IsPreviousDigest(previous));
        Assert.False(new VersionedBusinessFingerprint(current, current).IsValid);
        Assert.False(new VersionedBusinessFingerprint(current, previous[..63]).IsValid);
        Assert.False(new VersionedBusinessFingerprint(current, previous + "a").IsValid);
        Assert.False(new VersionedBusinessFingerprint(current, new string('z', 64)).IsValid);
        Assert.False(new VersionedBusinessFingerprint(current[..46], previous).IsValid);
        Assert.False(new VersionedBusinessFingerprint(current + "a", previous).IsValid);
        Assert.False(new VersionedBusinessFingerprint("v2:" + new string('!', 44), previous).IsValid);
    }

    [Fact]
    public void Legacy_and_snapshot_payload_capacity_remains_exact_UTF16()
    {
        Assert.Equal(2000, IdempotencyCompletion.MaxPayloadLength);
        var resource = Guid.NewGuid();
        DateTime time = DateTime.UtcNow;
        foreach (string payload in new[] { "x", new string('x', 1999), new string('x', 2000), string.Concat(Enumerable.Repeat("😀", 1000)) })
        {
            Assert.Equal(payload, IdempotencyCompletion.ForResource(resource, time, payload).Payload);
            Assert.True(IdempotencyCompletion.HasEvidence(resource, payload, IdempotencyCompletion.FirstSnapshotVersion));
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => IdempotencyCompletion.ForResource(resource, time, new string('x', 2001)));
        Assert.False(IdempotencyCompletion.HasEvidence(resource, new string('x', 2001), IdempotencyCompletion.FirstSnapshotVersion));
        Assert.Null(IdempotencyCompletion.ForResource(resource, time).Payload);
        Assert.False(IdempotencyCompletion.HasEvidence(resource, null, IdempotencyCompletion.FirstSnapshotVersion));
        Assert.False(IdempotencyCompletion.HasEvidence(resource, "", IdempotencyCompletion.FirstSnapshotVersion));
        Assert.False(IdempotencyCompletion.HasEvidence(resource, " ", IdempotencyCompletion.FirstSnapshotVersion));
    }
}
