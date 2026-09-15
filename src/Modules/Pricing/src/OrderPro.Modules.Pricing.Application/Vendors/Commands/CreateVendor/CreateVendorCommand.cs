using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Pricing.Application.Vendors.Commands.CreateVendor;

public sealed record CreateVendorCommand(
    string Name,
    string Code,
    string IdempotencyKey,
    string? Phone = null,
    string? Address = null,
    string? EconomicCode = null,
    string? ImagePath = null,
    bool IsActive = true) : ICommand<Guid>;
