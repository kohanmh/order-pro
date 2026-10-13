using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Ordering.Application.Shipments;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminSubstitutions;

public sealed record GetAdminSubstitutionsQuery(int Page, int PageSize)
    : IQuery<PaginatedResult<ProductSubstitutionResponse>>;
