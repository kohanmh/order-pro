using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Pricing.Application.Vendors.Commands.UpdateVendor;

public sealed record UpdateVendorCommand(
    Guid Id,
    string Name,
    string Code,
    bool IsActive,
    string RowVersion,
    string IdempotencyKey,
    string? Phone = null,
    string? Address = null,
    string? EconomicCode = null,
    string? ImagePath = null) : ICommand;
