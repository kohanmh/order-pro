using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Finance.Application.Abstractions.Concurrency;

namespace OrderPro.Modules.Finance.Application.Wallets.Queries.GetWallets;

public sealed record GetWalletsQuery(Guid? CustomerId, string? Cursor, int? Limit)
    : IQuery<FinancePageResponse<WalletResponse>>;
