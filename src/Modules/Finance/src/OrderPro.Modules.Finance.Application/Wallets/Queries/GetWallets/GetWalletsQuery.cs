using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Finance.Application.Wallets;

namespace OrderPro.Modules.Finance.Application.Wallets.Queries.GetWallets;

public sealed record GetWalletsQuery(
    int Page,
    int PageSize,
    string SearchTerm = "",
    Guid? CustomerId = null,
    string AccessToken = "") : IQuery<PaginatedResult<WalletAdminResponse>>;
