using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletTopUpReceipt;

public sealed record GetWalletTopUpReceiptQuery(
    Guid TopUpId,
    Guid ActorId,
    bool CanReadFinance,
    string AccessToken) : IQuery<WalletReceiptResponse>;
