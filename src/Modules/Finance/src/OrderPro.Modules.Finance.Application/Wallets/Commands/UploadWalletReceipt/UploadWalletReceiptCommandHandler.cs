using OrderPro.Modules.Finance.Domain.WalletTopUpRequests;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Abstractions.Wallets;

namespace OrderPro.Modules.Finance.Application.Wallets.Commands.UploadWalletReceipt;

internal sealed class UploadWalletReceiptCommandHandler(IWalletReceiptStore? store = null)
    : ICommandHandler<UploadWalletReceiptCommand, UploadWalletReceiptResponse>
{
    public async Task<Result<UploadWalletReceiptResponse>> Handle(
        UploadWalletReceiptCommand request,
        CancellationToken cancellationToken)
    {
        if (store is null)
        {
            return Result.Failure<UploadWalletReceiptResponse>(WalletTopUpErrors.ReceiptStoreUnavailable);
        }

        Error? validation = WalletTopUpInputPolicy.ValidateReceiptError(request.FileName, request.Content);
        if (validation is not null)
        {
            return Result.Failure<UploadWalletReceiptResponse>(validation);
        }

        string? extension = WalletTopUpInputPolicy.DetectExtension(request.FileName, request.Content);
        if (extension is null)
        {
            return Result.Failure<UploadWalletReceiptResponse>(WalletTopUpErrors.ReceiptInvalid);
        }

        Result<string> saved = await store.SaveAsync(request.Content, extension, cancellationToken);
        return saved.IsFailure
            ? Result.Failure<UploadWalletReceiptResponse>(saved.Error)
            : new UploadWalletReceiptResponse(saved.Value);
    }
}
