using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Ordering.Application.Admin;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminExceptions;

public sealed record GetAdminExceptionsQuery(int Page, int PageSize)
    : IQuery<PaginatedResult<AdminExceptionResponse>>;
