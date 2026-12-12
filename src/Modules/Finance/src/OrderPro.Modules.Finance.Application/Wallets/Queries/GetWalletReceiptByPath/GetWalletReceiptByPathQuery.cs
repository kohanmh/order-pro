namespace OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletReceiptByPath;

public sealed record GetWalletReceiptByPathQuery(
    string ReceiptPath,
    Guid ActorId,
    bool CanReadFinance) : IQuery<WalletReceiptResponse>;
