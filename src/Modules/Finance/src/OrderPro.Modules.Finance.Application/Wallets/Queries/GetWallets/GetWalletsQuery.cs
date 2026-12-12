using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Finance.Application.Wallets.Queries.GetWallets;

public sealed record GetWalletsQuery(
    int Page,
    int PageSize,
    string SearchTerm = "",
    Guid? CustomerId = null) : IQuery<PaginatedResult<WalletAdminResponse>>;
