using OrderPro.Modules.Finance.Domain.Wallets;
using OrderPro.Modules.Finance.Domain.WalletTopUpRequests;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Abstractions.Wallets;

namespace OrderPro.Modules.Finance.Infrastructure.Wallets;

internal sealed class FileSystemWalletReceiptStore(
    IOptions<WalletReceiptStorageOptions> options,
    IHostEnvironment environment) : IWalletReceiptStore
{
    private readonly string _root = ResolveRoot(options.Value.StorageRoot, environment);

    public async Task<Result<string>> SaveAsync(
        byte[] content,
        string extension,
        CancellationToken cancellationToken = default)
    {
        DateTime utc = DateTime.UtcNow;
        string relative =
            $"wallet_receipts/{utc:yyyy}/{utc:MM}/{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
        Result<string> target = Resolve(relative);
        if (target.IsFailure)
        {
            return Result.Failure<string>(target.Error);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(target.Value)!);
        await using var output = new FileStream(
            target.Value,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            64 * 1024,
            FileOptions.Asynchronous | FileOptions.WriteThrough);
        await output.WriteAsync(content, cancellationToken);
        return relative;
    }

    public Task<Result<Stream>> OpenReadAsync(
        string objectKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string? normalized = WalletReceiptPathPolicy.Normalize(objectKey);
        if (normalized is null)
        {
            return Task.FromResult(Result.Failure<Stream>(WalletTopUpErrors.InvalidReceiptKey));
        }

        Result<string> target = Resolve(normalized);
        if (target.IsFailure)
        {
            return Task.FromResult(Result.Failure<Stream>(target.Error));
        }

        if (!File.Exists(target.Value))
        {
            return Task.FromResult(Result.Failure<Stream>(WalletTopUpErrors.ReceiptNotFound));
        }

#pragma warning disable CA2000 // caller owns the returned stream
        return Task.FromResult<Result<Stream>>(OpenReadStream(target.Value));
#pragma warning restore CA2000
    }

    private Result<string> Resolve(string objectKey)
    {
        string relative = objectKey.Replace('/', Path.DirectorySeparatorChar);
        string target = Path.GetFullPath(Path.Combine(_root, relative));
        return target.StartsWith(_root, StringComparison.OrdinalIgnoreCase)
            ? target
            : Result.Failure<string>(WalletTopUpErrors.InvalidReceiptKey);
    }

    private static string ResolveRoot(string configured, IHostEnvironment environment)
    {
        string root = string.IsNullOrWhiteSpace(configured)
            ? Path.Combine(environment.ContentRootPath, "wallet-receipts")
            : configured;
        string full = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        Directory.CreateDirectory(full);
        return full;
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
