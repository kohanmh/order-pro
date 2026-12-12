namespace OrderPro.Modules.Assistant.Application.Abstractions.Pricing;

public sealed record AssistantResolvedOffer(
    Guid ProductId,
    int RequestedQuantity,
    Guid? VendorBranchId,
    Guid? VendorProductId,
    string? SkipReason,
    string? Name = null);
