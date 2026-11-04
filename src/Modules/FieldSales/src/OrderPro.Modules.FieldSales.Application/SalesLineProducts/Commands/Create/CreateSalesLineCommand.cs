using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.FieldSales.Application.SalesLineProducts.Moldes;

namespace OrderPro.Modules.FieldSales.Application.SalesLineProducts.Commands.Create;

public sealed record CreateSalesLineCommand(
    string Name,
    string Code,
    Guid? VendorBranchId,
    decimal? OutSourceId,
    bool IsActive) : ICommand<SalesLineResponse>;
