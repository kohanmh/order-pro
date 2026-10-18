using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.FieldSales.Application.SalesLineProducts.Moldes;

namespace OrderPro.Modules.FieldSales.Application.SalesLineProducts.Commands.Replace;

public sealed record ReplaceSalesLineProductsCommand(Guid SalesLineId, IReadOnlyList<Guid> ProductIds)
    : ICommand<ReplaceSalesLineProductsResponse>;
