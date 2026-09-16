using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Finance.Application.Abstractions.Concurrency;

namespace OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletLedger;

public sealed record GetWalletLedgerQuery(Guid? CustomerId, string? Cursor, int? Limit)
    : IQuery<FinancePageResponse<WalletLedgerResponse>>;
