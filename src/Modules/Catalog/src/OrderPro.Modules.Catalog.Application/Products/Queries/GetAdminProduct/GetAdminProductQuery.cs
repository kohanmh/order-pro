using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProducts;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProduct;

public sealed record GetAdminProductQuery(Guid Id) : IQuery<ProductAdminResponse>;
