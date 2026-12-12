namespace OrderPro.Modules.Finance.Application.Wallets.Commands.UploadWalletReceipt;

internal sealed class UploadWalletReceiptCommandValidator : AbstractValidator<UploadWalletReceiptCommand>
{
    public UploadWalletReceiptCommandValidator()
    {
        RuleFor(x => x.Content).NotEmpty();
        RuleFor(x => x.FileName).NotEmpty().MaximumLength(260);
    }
}
