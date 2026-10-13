using FluentValidation;
using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Finance.Application.Wallets.Commands.UploadWalletReceipt;

public sealed record UploadWalletReceiptCommand(
    byte[] Content,
    string FileName) : ICommand<UploadWalletReceiptResponse>;

public sealed record UploadWalletReceiptResponse(string ReceiptObjectKey);

internal sealed class UploadWalletReceiptCommandValidator : AbstractValidator<UploadWalletReceiptCommand>
{
    public UploadWalletReceiptCommandValidator()
    {
        RuleFor(x => x.Content).NotEmpty();
        RuleFor(x => x.FileName).NotEmpty().MaximumLength(260);
    }
}
