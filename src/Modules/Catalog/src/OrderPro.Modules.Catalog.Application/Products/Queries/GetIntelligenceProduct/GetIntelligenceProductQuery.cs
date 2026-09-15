using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetIntelligenceProducts;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetIntelligenceProduct;

public sealed record GetIntelligenceProductQuery(Guid Id) : IQuery<IntelligenceProductResponse>;
