using OrderPro.BuildingBlocks.Application.EventBus;

namespace OrderPro.Modules.Pricing.IntegrationEvents;

[PublishedIntegrationEvent(1)]
public sealed class VendorProductArchivedIntegrationEvent : IntegrationEvent
{
    public VendorProductArchivedIntegrationEvent(
        Guid id,
        DateTime occurredOnUtc,
        Guid vendorProductId,
        Guid vendorId,
        Guid vendorBranchId,
        Guid productId,
        string vendorSku,
        int? minimumQuantity,
        bool isActive,
        long sourceVersion,
        DateTime sourceUpdatedAtUtc): base(id, occurredOnUtc)
    {
        VendorProductId = vendorProductId;
        VendorId = vendorId;
        VendorBranchId = vendorBranchId;
        ProductId = productId;
        VendorSku = vendorSku;
        MinimumQuantity = minimumQuantity;
        IsActive = isActive;
        SourceVersion = sourceVersion;
        SourceUpdatedAtUtc = sourceUpdatedAtUtc;
    }

    public Guid VendorProductId { get; init; }
    public Guid VendorId { get; init; }
    public Guid VendorBranchId { get; init; }
    public Guid ProductId { get; init; }
    public string VendorSku { get; init; }
    public int? MinimumQuantity { get; init; }
    public bool IsActive { get; init; }
    public long SourceVersion { get; init; }
    public DateTime SourceUpdatedAtUtc { get; init; }
}
