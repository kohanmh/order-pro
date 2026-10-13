using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletTopUps;

public sealed record GetWalletTopUpsQuery(
    string? Status,
    int Page = 1,
    int PageSize = 20) : IQuery<PaginatedResult<WalletTopUpResponse>>;
