using OrderPro.Modules.Ordering.Domain.ProofOfDeliveryDeletionJobs;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.UnitTests;

public sealed class ProofRetentionTests
{
    [Fact]
    public void LeasePreventsConcurrentDeletionAndAllowsStaleRecovery()
    {
        DateTime now = DateTime.UtcNow;
        ProofOfDeliveryDeletionJob job = OrderingFactory.Value(ProofOfDeliveryDeletionJob.Enqueue(
            "proof_of_delivery/photos/object.webp",
            ProofKind.Photo,
            now));

        Result<Guid> owner = job.Claim(now, TimeSpan.FromMinutes(1));
        Assert.True(owner.IsSuccess);

        Result<Guid> concurrent = job.Claim(now.AddSeconds(30), TimeSpan.FromMinutes(1));
        Assert.True(concurrent.IsFailure);
        Assert.Equal(ProofErrors.JobBusy.Code, concurrent.Error.Code);

        Result<Guid> recovered = job.Claim(now.AddMinutes(2), TimeSpan.FromMinutes(1));
        Assert.True(recovered.IsSuccess);
        Assert.NotEqual(owner.Value, recovered.Value);

        Assert.True(job.Complete(recovered.Value, now.AddMinutes(2)).IsSuccess);
        Assert.Equal("", job.StoredName);
        Assert.False(job.CanClaim(now.AddMinutes(5), TimeSpan.FromMinutes(1)));
    }

    [Theory]
    [InlineData("../secret")]
    [InlineData("proof_of_delivery/photos/../secret")]
    [InlineData("proof_of_delivery/signatures/wrong.jpg")]
    [InlineData("proof_of_delivery/photos/")]
    public void ProofNamesCannotEscapeKindPrefix(string name)
    {
        Result<ProofOfDeliveryDeletionJob> result = ProofOfDeliveryDeletionJob.Enqueue(
            name,
            ProofKind.Photo,
            DateTime.UtcNow);

        Assert.True(result.IsFailure);
        Assert.Equal(ProofErrors.InvalidStoredName.Code, result.Error.Code);
    }
}
