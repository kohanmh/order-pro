using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletLedger;

public sealed record GetWalletLedgerQuery(
    Guid? CustomerId,
    int Page = 1,
    int PageSize = 20,
    string SearchTerm = "") : IQuery<PaginatedResult<WalletLedgerResponse>>;
