using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.FieldSales.Application.SalesLines;

public sealed record GetSalesLinesQuery() : IQuery<IReadOnlyList<SalesLineResponse>>;
