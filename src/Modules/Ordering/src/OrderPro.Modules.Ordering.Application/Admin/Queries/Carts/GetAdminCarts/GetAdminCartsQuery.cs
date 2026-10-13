using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminCarts;

public sealed record GetAdminCartsQuery(
    int Page,
    int PageSize,
    Guid? CustomerId,
    string AccessToken,
    string? Occupancy = null) : IQuery<PaginatedResult<AdminCartResponse>>;
