using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Pricing.Application.Vendors.Commands.UpdateVendorBranch;

public sealed record UpdateVendorBranchCommand(
    Guid Id,
    Guid VendorId,
    string Name,
    string Code,
    bool IsActive,
    string RowVersion,
    string IdempotencyKey,
    string? Phone = null,
    string? Address = null,
    IReadOnlyList<Guid>? SupportedPaymentMethodIds = null,
    IReadOnlyList<Guid>? SupportedDeliveryMethodIds = null) : ICommand;
