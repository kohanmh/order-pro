using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.FieldSales.Application.SalesLineProducts.Queries;

public sealed record GetSalesLineProductsQuery(Guid? SalesLineId, string AccessToken)
    : IQuery<IReadOnlyList<SalesLineProductResponse>>;
