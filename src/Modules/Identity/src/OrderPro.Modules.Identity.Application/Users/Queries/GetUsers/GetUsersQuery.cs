using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Identity.Application.Users.Queries.GetUsers;

public sealed record GetUsersQuery(
    int Page,
    int PageSize,
    string SearchTerm = "") : IQuery<PaginatedResult<UserItemResponse>>;