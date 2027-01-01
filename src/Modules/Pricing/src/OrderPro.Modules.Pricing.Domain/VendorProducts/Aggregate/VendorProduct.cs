using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Domain.VendorBranches;
using OrderPro.Modules.Pricing.Domain.VendorPrices;
using OrderPro.Modules.Pricing.Domain.VendorProducts.Events;

namespace OrderPro.Modules.Pricing.Domain.VendorProducts;

public sealed class VendorProduct : AggregateRoot<Guid>
{
    private readonly List<VendorPrice> _prices = [];

    private VendorProduct()
    {
    }

    private VendorProduct(
        Guid id,
        Guid vendorBranchId,
        Guid productId,
        DateTime now) : base(id)
    {
        VendorBranchId = vendorBranchId;
        ProductId = productId;
        VendorSku = string.Empty;
        IsActive = true;
        CreatedAtUtc = now;
        UpdatedAtUtc = now;
    }

    public Guid VendorBranchId { get; private set; }
    public Guid ProductId { get; private set; }
    public string VendorSku { get; private set; } = null!;
    public int? MinimumQuantity { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public VendorBranch VendorBranch { get; private set; } = null!;
    public IReadOnlyCollection<VendorPrice> Prices => _prices.AsReadOnly();

    public static Result<VendorProduct> Create(
        Guid vendorBranchId,
        Guid vendorId,
        Guid productId,
        string? vendorSku,
        int? minimumQuantity,
        bool isActive,
        DateTime now) =>
        Create(Guid.NewGuid(), vendorBranchId, vendorId, productId, vendorSku, minimumQuantity, isActive, now);

    public static Result<VendorProduct> Create(
        Guid id,
        Guid vendorBranchId,
        Guid vendorId,
        Guid productId,
        string? vendorSku,
        int? minimumQuantity,
        bool isActive,
        DateTime now)
    {
        if (id == Guid.Empty || vendorBranchId == Guid.Empty || vendorId == Guid.Empty || productId == Guid.Empty)
        {
            return Result.Failure<VendorProduct>(VendorProductErrors.IdentifiersRequired);
        }

        var vendorProduct = new VendorProduct(id, vendorBranchId, productId, now);

        Result applied = vendorProduct.ApplyState(
            vendorBranchId,
            productId,
            vendorSku,
            minimumQuantity,
            isActive,
            now);

        if (applied.IsFailure)
        {
            return Result.Failure<VendorProduct>(applied.Error);
        }

        vendorProduct.Raise(new VendorProductCreatedDomainEvent(
            vendorProduct.Id,
            vendorId,
            vendorProduct.VendorBranchId,
            vendorProduct.ProductId,
            vendorProduct.VendorSku,
            vendorProduct.MinimumQuantity,
            vendorProduct.IsActive,
            sourceVersion: vendorProduct.UpdatedAtUtc.Ticks,
            sourceUpdatedAtUtc: vendorProduct.UpdatedAtUtc));

        return vendorProduct;
    }

    public Result Configure(
        Guid vendorBranchId,
        Guid vendorId,
        Guid productId,
        string? sku,
        int? minimum,
        bool isActive,
        DateTime now)
    {
        if (vendorId == Guid.Empty)
        {
            return Result.Failure(VendorProductErrors.IdentifiersRequired);
        }

        Result applied = ApplyState(vendorBranchId, productId, sku, minimum, isActive, now);
        if (applied.IsFailure)
        {
            return applied;
        }

        Raise(new VendorProductUpdatedDomainEvent(
            Id,
            vendorId,
            VendorBranchId,
            ProductId,
            VendorSku,
            MinimumQuantity,
            IsActive,
            sourceVersion: UpdatedAtUtc.Ticks,
            sourceUpdatedAtUtc: UpdatedAtUtc));

        return Result.Success();
    }

    public void Archive(Guid vendorId, DateTime now)
    {
        if (!IsActive || vendorId == Guid.Empty)
        {
            return;
        }

        IsActive = false;
        UpdatedAtUtc = now;

        Raise(new VendorProductArchivedDomainEvent(
            Id,
            vendorId,
            VendorBranchId,
            ProductId,
            VendorSku,
            MinimumQuantity,
            IsActive,
            sourceVersion: UpdatedAtUtc.Ticks,
            sourceUpdatedAtUtc: UpdatedAtUtc));
    }

    private Result ApplyState(
        Guid vendorBranchId,
        Guid productId,
        string? sku,
        int? minimum,
        bool isActive,
        DateTime now)
    {
        if (vendorBranchId == Guid.Empty || productId == Guid.Empty)
        {
            return Result.Failure(VendorProductErrors.IdentifiersRequired);
        }

        if (minimum is < 1)
        {
            return Result.Failure(VendorProductErrors.InvalidMinimumQuantity);
        }

        VendorBranchId = vendorBranchId;
        ProductId = productId;
        VendorSku = (sku ?? string.Empty).Trim();
        MinimumQuantity = minimum;
        IsActive = isActive;
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result<int> FirstValidOrderQuantity(int productMinimum, int productMaximum, int packSize)
    {
        if (productMinimum < 1)
        {
            return Result.Failure<int>(VendorProductErrors.InvalidProductMinimum);
        }

        if (packSize < 1)
        {
            return Result.Failure<int>(VendorProductErrors.InvalidPackSize);
        }

        OrderQuantityDecision bounds = OrderQuantityMath.Describe(
            productMinimum,
            MinimumQuantity,
            productMaximum,
            offerMaximum: null,
            packSize,
            OrderMinimumCombination.OfferWhenPresent);
        if (bounds.RejectionCode == OrderQuantityMath.Overflow)
        {
            return Result.Failure<int>(VendorProductErrors.NoPackMultipleInRange);
        }

        if (!bounds.CanPurchase || bounds.FirstValidQuantity is not int first)
        {
            return Result.Failure<int>(VendorProductErrors.NoPackMultipleInRange);
        }

        return first;
    }
}
