namespace OrderPro.Modules.Finance.Infrastructure.Wallets;

internal sealed class WalletReceiptStorageOptions
{
    public const string SectionName = "Finance:Receipts";

    public string StorageRoot { get; init; } = string.Empty;
}
