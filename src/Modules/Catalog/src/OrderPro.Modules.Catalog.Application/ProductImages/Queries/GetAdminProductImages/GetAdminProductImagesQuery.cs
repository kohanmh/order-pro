using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Catalog.Application.ProductImages.Queries.GetAdminProductImages;

public sealed record GetAdminProductImagesQuery(
    int Page,
    int PageSize,
    string SearchTerm = "") : IQuery<PaginatedResult<ProductImageAdminResponse>>;
