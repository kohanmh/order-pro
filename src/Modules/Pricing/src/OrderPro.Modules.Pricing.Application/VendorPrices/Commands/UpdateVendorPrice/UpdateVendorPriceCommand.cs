using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Pricing.Application.VendorPrices.Commands.UpdateVendorPrice;

public sealed record UpdateVendorPriceCommand(
    Guid Id,
    Guid VendorProductId,
    int MinimumQuantity,
    decimal Price,
    decimal UnitCost,
    DateTime ValidFromUtc,
    bool IsActive,
    string RowVersion,
    string IdempotencyKey,
    string AccessToken,
    Guid? CustomerId = null,
    Guid? StoreId = null,
    DateTime? ValidUntilUtc = null,
    Guid? ActorUserId = null) : ICommand;
