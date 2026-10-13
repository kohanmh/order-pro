using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Finance.Application.Abstractions.Wallets;

public interface IWalletReceiptStore
{
    Task<Result<string>> SaveAsync(
        byte[] content,
        string extension,
        CancellationToken cancellationToken = default);

    Task<Result<Stream>> OpenReadAsync(
        string objectKey,
        CancellationToken cancellationToken = default);
}
