namespace OrderPro.Modules.Finance.Application.Wallets.Commands.UploadWalletReceipt;

public sealed record UploadWalletReceiptCommand(
    byte[] Content,
    string FileName) : ICommand<UploadWalletReceiptResponse>;

public sealed record UploadWalletReceiptResponse(string ReceiptObjectKey);
