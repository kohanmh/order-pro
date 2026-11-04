using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Domain.VendorPrices;
using OrderPro.Modules.Pricing.Domain.Vendors;

namespace OrderPro.Modules.Pricing.Domain.VendorProducts;

public sealed class VendorProduct : Entity
{
    private readonly List<VendorPrice> _prices = [];

    private VendorProduct()
    {
    }

    public Guid Id { get; private set; }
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
        Guid productId,
        string? vendorSku,
        int? minimumQuantity,
        DateTime now)
    {
        if (vendorBranchId == Guid.Empty || productId == Guid.Empty)
        {
            return Result.Failure<VendorProduct>(VendorProductErrors.IdentifiersRequired);
        }

        var vendorProduct = new VendorProduct
        {
            Id = Guid.NewGuid(),
            VendorBranchId = vendorBranchId,
            ProductId = productId,
            VendorSku = string.Empty,
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        Result configured = vendorProduct.Configure(vendorSku, minimumQuantity, true, now);
        return configured.IsFailure
            ? Result.Failure<VendorProduct>(configured.Error)
            : vendorProduct;
    }

    public Result Configure(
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

    public Result Configure(string? sku, int? minimum, bool isActive, DateTime now) =>
        Configure(VendorBranchId, ProductId, sku, minimum, isActive, now);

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

        int minimum = MinimumQuantity is > 0 ? MinimumQuantity.Value : productMinimum;
        int first = checked((minimum + packSize - 1) / packSize * packSize);
        if (productMaximum > 0 && first > productMaximum)
        {
            return Result.Failure<int>(VendorProductErrors.NoPackMultipleInRange);
        }

        return first;
    }

    public void Archive() => IsActive = false;
}
