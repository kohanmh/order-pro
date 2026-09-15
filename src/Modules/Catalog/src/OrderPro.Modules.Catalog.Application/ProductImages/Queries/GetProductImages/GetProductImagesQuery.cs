using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.Application.ProductImages.Queries.GetAdminProductImages;

namespace OrderPro.Modules.Catalog.Application.ProductImages.Queries.GetProductImages;

public sealed record GetProductImagesQuery(
    Guid ProductId,
    int Page,
    int PageSize,
    string SearchTerm = "") : IQuery<PaginatedResult<ProductImageAdminResponse>>;
