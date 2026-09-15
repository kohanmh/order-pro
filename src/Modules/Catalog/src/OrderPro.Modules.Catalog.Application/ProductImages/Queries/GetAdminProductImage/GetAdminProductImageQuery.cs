using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Catalog.Application.ProductImages.Queries.GetAdminProductImages;

namespace OrderPro.Modules.Catalog.Application.ProductImages.Queries.GetAdminProductImage;

public sealed record GetAdminProductImageQuery(Guid Id) : IQuery<ProductImageAdminResponse>;
