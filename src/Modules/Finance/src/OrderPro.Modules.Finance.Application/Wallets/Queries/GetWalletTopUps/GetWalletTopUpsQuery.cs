using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletTopUps;

public sealed record GetWalletTopUpsQuery(string? Status) : IQuery<IReadOnlyList<WalletTopUpResponse>>;
