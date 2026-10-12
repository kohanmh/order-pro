using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Pricing.Application.VendorPrices.Commands.CreateVendorPrice;

public sealed record CreateVendorPriceCommand(
    Guid VendorProductId,
    int MinimumQuantity,
    decimal Price,
    decimal UnitCost,
    DateTime ValidFromUtc,
    string IdempotencyKey,
    string AccessToken,
    Guid? CustomerId = null,
    Guid? StoreId = null,
    DateTime? ValidUntilUtc = null,
    bool IsActive = true,
    Guid? CreatedByUserId = null) : ICommand<Guid>;
