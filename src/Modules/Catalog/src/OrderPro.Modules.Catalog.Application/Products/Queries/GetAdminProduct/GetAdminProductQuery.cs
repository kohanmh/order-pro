using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProduct;

public sealed record GetAdminProductQuery(Guid Id) : IQuery<ProductAdminDetailResponse>;
