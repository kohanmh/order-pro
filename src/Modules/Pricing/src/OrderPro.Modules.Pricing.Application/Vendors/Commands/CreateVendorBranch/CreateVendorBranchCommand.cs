using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Pricing.Application.Vendors.Commands.CreateVendorBranch;

public sealed record CreateVendorBranchCommand(
    Guid VendorId,
    string Name,
    string Code,
    string IdempotencyKey,
    string? Phone = null,
    string? Address = null,
    bool IsActive = true,
    IReadOnlyList<Guid>? SupportedPaymentMethodIds = null,
    IReadOnlyList<Guid>? SupportedDeliveryMethodIds = null) : ICommand<Guid>;
