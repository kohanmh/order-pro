using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProducts;

public sealed record GetAdminProductsQuery(
    int Page,
    int PageSize,
    string SearchTerm = "",
    bool? HasImage = null) : IQuery<PaginatedResult<ProductAdminResponse>>;
