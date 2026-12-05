using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.ProductStockAlerts.Commands.CreateProductStockAlert;

public sealed record CreateProductStockAlertCommand(
    Guid UserId,
    Guid CustomerId,
    Guid StoreId,
    Guid VendorProductId) : ICommand<Guid>;
