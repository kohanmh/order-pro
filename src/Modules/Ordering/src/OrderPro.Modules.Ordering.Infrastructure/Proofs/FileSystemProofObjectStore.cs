using OrderPro.Modules.Ordering.Domain.ProofOfDeliveryDeletionJobs;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Proofs;

namespace OrderPro.Modules.Ordering.Infrastructure.Proofs;

internal sealed class FileSystemProofObjectStore(ProofStorageOptions options) : IProofObjectStore
{
    private readonly string _root =
        Path.GetFullPath(options.StorageRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
        + Path.DirectorySeparatorChar;

    public Task<Result> DeleteAsync(string objectKey, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Result<string> target = Resolve(objectKey);
        if (target.IsFailure)
        {
            return Task.FromResult(Result.Failure(target.Error));
        }

        if (File.Exists(target.Value))
        {
            File.Delete(target.Value);
        }

        return Task.FromResult(Result.Success());
    }

    public Task<Result<Stream>> OpenReadAsync(string objectKey, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Result<string> target = Resolve(objectKey);
        if (target.IsFailure)
        {
            return Task.FromResult(Result.Failure<Stream>(target.Error));
        }

        if (!File.Exists(target.Value))
        {
            return Task.FromResult(Result.Failure<Stream>(ProofErrors.NotFound));
        }

#pragma warning disable CA2000 // caller owns the returned stream
        return Task.FromResult<Result<Stream>>(OpenReadStream(target.Value));
#pragma warning restore CA2000
    }

    public async Task<Result> WriteAsync(string objectKey, Stream content, CancellationToken cancellationToken)
    {
        Result<string> target = Resolve(objectKey);
        if (target.IsFailure)
        {
            return Result.Failure(target.Error);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(target.Value)!);
        await using var output = new FileStream(
            target.Value,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            64 * 1024,
            FileOptions.Asynchronous | FileOptions.WriteThrough);
        await content.CopyToAsync(output, cancellationToken);
        return Result.Success();
    }

    private Result<string> Resolve(string objectKey)
    {
        string target = Path.GetFullPath(Path.Combine(_root, objectKey.Replace('/', Path.DirectorySeparatorChar)));
        return target.StartsWith(_root, StringComparison.OrdinalIgnoreCase)
            ? target
            : Result.Failure<string>(ProofErrors.InvalidStoredName);
    }

    private static FileStream OpenReadStream(string path) =>
        new(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            64 * 1024,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
}
