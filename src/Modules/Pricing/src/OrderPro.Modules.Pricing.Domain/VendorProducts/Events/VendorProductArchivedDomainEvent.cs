using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Pricing.Domain.VendorProducts.Events;

public sealed class VendorProductArchivedDomainEvent(
    Guid vendorProductId,
    Guid vendorId, 
    Guid vendorBranchId,
    Guid productId, 
    string? vendorSku,
    int? minimumQuantity,
    bool isActive,
    long sourceVersion,
    DateTime sourceUpdatedAtUtc): DomainEvent
{
    public Guid VendorProductId { get; init; } = vendorProductId;
    public Guid VendorId{get;init;}=vendorId;
    public Guid VendorBranchId { get; init; }=vendorBranchId;
    public Guid ProductId { get; init; } = productId;
    public string VendorSku { get;init; } = vendorSku?.Trim()??"";
    public int? MinimumQuantity { get; }=minimumQuantity;
    public bool IsActive { get; }=isActive;
    public long SourceVersion { get; }=sourceVersion;
    public DateTime SourceUpdatedAtUtc { get; }=sourceUpdatedAtUtc;
}