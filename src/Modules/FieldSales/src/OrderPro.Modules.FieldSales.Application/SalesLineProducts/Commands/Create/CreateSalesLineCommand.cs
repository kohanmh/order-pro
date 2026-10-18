using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.FieldSales.Application.SalesLineProducts.Moldes;

namespace OrderPro.Modules.FieldSales.Application.SalesLineProducts.Commands.Create;

public sealed record CreateSalesLineCommand(string Name, string Code, Guid? VendorBranchId, bool IsActive)
    : ICommand<SalesLineResponse>;
