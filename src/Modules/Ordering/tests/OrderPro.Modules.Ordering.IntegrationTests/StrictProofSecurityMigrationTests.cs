using OrderPro.Modules.Ordering.Domain.ProofOfDeliveryDeletionJobs;
using OrderPro.Modules.Ordering.Domain.RouteStops;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Proofs;
using OrderPro.Modules.Ordering.Application.Proofs;
using OrderPro.Modules.Ordering.Application.Proofs.Commands.UploadProofOfDelivery;
using OrderPro.Modules.Ordering.Infrastructure.Proofs;

namespace OrderPro.Modules.Ordering.IntegrationTests;

public sealed class StrictProofSecurityMigrationTests
{
    private static readonly DateTime Now = new(2026, 8, 22, 12, 0, 0, DateTimeKind.Utc);
    private static readonly Guid User = Guid.NewGuid();
    private static readonly Guid Driver = Guid.NewGuid();
    private static readonly Guid Owner = Guid.NewGuid();

    [Fact]
    public void AnonymousDownloadRequiresLogin() =>
        Assert.False(ProofAccessPolicy.CanRead(Guid.Empty, false, Driver, Owner));

    [Fact]
    public void SameTenantMemberCanDownloadWithPrivateHeaders()
    {
        Assert.True(ProofAccessPolicy.CanRead(Owner, false, Driver, Owner));
        Assert.Equal("private, no-store, max-age=0", ProofDownloadPolicy.PrivateHeaders["Cache-Control"]);
    }

    [Fact]
    public void MemberWithExplicitOtherStoreCannotDownload() =>
        Assert.False(ProofAccessPolicy.CanRead(User, false, Driver, Owner));

    [Fact]
    public void RouteDriverCanDownloadWithoutCustomerMembership() =>
        Assert.True(ProofAccessPolicy.CanRead(Driver, false, Driver, Owner));

    [Fact]
    public void StaffRoutestopOperatorCanDownloadRecordedProof() =>
        Assert.True(ProofAccessPolicy.CanRead(User, true, Driver, Owner));

    [Fact]
    public void StaffRoutestopPermissionCanRecordProof()
    {
        RouteStop stop = Stop();
        Assert.True(stop.Deliver(null, "proof_of_delivery/photos/random.jpg", null, null, Now).IsSuccess);
        Assert.Equal(RouteStopStatus.Delivered, stop.Status);
    }

    [Fact]
    public void LegacyUnicodeAndSpaceFilenameRemainsPrivatelyCompatible()
    {
        Result<string> name = ProofOfDeliveryDeletionJob.ValidateName(
            "proof_of_delivery/photos/تحویل قدیمی old.jpg",
            ProofKind.Photo);
        Assert.True(name.IsSuccess);
        Assert.Equal("proof_of_delivery/photos/تحویل قدیمی old.jpg", name.Value);
    }

    [Theory]
    [InlineData("../secret.gif")]
    [InlineData("proof_of_delivery/photos/../secret.gif")]
    [InlineData("proof_of_delivery/photos\\secret.gif")]
    [InlineData("/proof_of_delivery/photos/secret.gif")]
    [InlineData("proof_of_delivery/photos//secret.gif")]
    [InlineData("proof_of_delivery/unknown/secret.gif")]
    public void PathTraversalIsRejected(string path)
    {
        Result<string> name = ProofOfDeliveryDeletionJob.ValidateName(path, ProofKind.Photo);
        Assert.True(name.IsFailure);
        Assert.Equal(ProofErrors.InvalidStoredName, name.Error);
    }

    [Fact]
    public async Task PathTraversalIsRejectedByCompatibilityEndpoint()
    {
        string root = TempRoot();
        try
        {
            var store = new FileSystemProofObjectStore(new ProofStorageOptions(root));
            Result<Stream> opened = await store.OpenReadAsync("../../secret.gif", TestContext.Current.CancellationToken);
            Assert.True(opened.IsFailure);
            Assert.Equal(ProofErrors.InvalidStoredName, opened.Error);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task UploadNamesAreRandomAndDoNotRetainPersonalNames()
    {
        var store = new MemoryStore();
        var handler = new UploadProofOfDeliveryCommandHandler(store);
        byte[] jpeg = [0xff, 0xd8, 0xff, 1];
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Result<ProofUploadResponse> first = await handler.Handle(
            new UploadProofOfDeliveryCommand(jpeg, "image/jpeg", jpeg.LongLength),
            cancellationToken);
        Result<ProofUploadResponse> second = await handler.Handle(
            new UploadProofOfDeliveryCommand(jpeg, "image/jpeg", jpeg.LongLength),
            cancellationToken);
        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);
        Assert.NotEqual(first.Value.ObjectKey, second.Value.ObjectKey);
        Assert.DoesNotContain("recipient", first.Value.ObjectKey, StringComparison.OrdinalIgnoreCase);
        Assert.StartsWith("proof_of_delivery/photos/", first.Value.ObjectKey, StringComparison.Ordinal);
        string file = first.Value.ObjectKey["proof_of_delivery/photos/".Length..^4];
        Assert.True(Guid.TryParseExact(file, "N", out _));
        Assert.EndsWith(".jpg", first.Value.ObjectKey, StringComparison.Ordinal);
    }

    [Fact]
    public void SecurityAuditDoesNotPrintFileNamesOrPii()
    {
        Assert.Contains("noindex", ProofDownloadPolicy.PrivateHeaders["X-Robots-Tag"], StringComparison.Ordinal);
        Result<ProofOfDeliveryDeletionJob> job = ProofOfDeliveryDeletionJob.Enqueue(
            $"proof_of_delivery/photos/{Guid.NewGuid():N}.jpg",
            ProofKind.Photo,
            Now);
        Assert.True(job.IsSuccess);
        string text = job.Value.ToString() ?? "";
        Assert.DoesNotContain(job.Value.StoredName, text, StringComparison.Ordinal);
        Assert.DoesNotContain("0912", text, StringComparison.Ordinal);
    }

    private static RouteStop Stop() =>
        RouteStop.Create(Guid.NewGuid(), Guid.NewGuid(), 1, "private address", "recipient", "09120000000").Value;

    private static string TempRoot()
    {
        string value = Path.Combine(Path.GetTempPath(), "orderpro-proof-strict-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(value);
        return value;
    }

    private sealed class MemoryStore : IProofObjectStore
    {
        public Dictionary<string, byte[]> Values { get; } = [];

        public Task<Result> DeleteAsync(string objectKey, CancellationToken cancellationToken)
        {
            if (!objectKey.StartsWith("proof_of_delivery/", StringComparison.Ordinal))
            {
                return Task.FromResult(Result.Failure(ProofErrors.InvalidStoredName));
            }

            Values.Remove(objectKey);
            return Task.FromResult(Result.Success());
        }

        public Task<Result<Stream>> OpenReadAsync(string objectKey, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(Result.Failure<Stream>(
                objectKey.StartsWith("proof_of_delivery/", StringComparison.Ordinal)
                    ? ProofErrors.NotFound
                    : ProofErrors.InvalidStoredName));
        }

        public async Task<Result> WriteAsync(string objectKey, Stream content, CancellationToken cancellationToken)
        {
            using var memory = new MemoryStream();
            await content.CopyToAsync(memory, cancellationToken);
            Values[objectKey] = memory.ToArray();
            return Result.Success();
        }
    }
}
