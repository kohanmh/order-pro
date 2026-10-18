using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.FieldSales.Application.SalesLineProducts.Moldes;

namespace OrderPro.Modules.FieldSales.Application.SalesLineProducts.Commands.Update;

public sealed record UpdateSalesLineCommand(
    Guid SalesLineId,
    string Name,
    string Code,
    Guid? VendorBranchId,
    bool IsActive,
    string RowVersion) : ICommand<SalesLineResponse>;
