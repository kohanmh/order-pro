using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.FieldSales.Application.SalesLineProducts.Moldes;

namespace OrderPro.Modules.FieldSales.Application.SalesLines;

public sealed record GetSalesLinesQuery() : IQuery<IReadOnlyList<SalesLineResponse>>;
