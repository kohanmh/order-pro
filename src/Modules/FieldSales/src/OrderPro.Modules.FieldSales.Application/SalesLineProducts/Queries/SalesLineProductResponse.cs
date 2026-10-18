namespace OrderPro.Modules.FieldSales.Application.SalesLineProducts.Queries;

public sealed record SalesLineProductItemResponse(Guid Id, string Name, string Sku);

public sealed record SalesLineProductResponse(
    Guid SalesLineId,
    IReadOnlyList<SalesLineProductItemResponse> Products);
