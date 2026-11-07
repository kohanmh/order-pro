namespace OrderPro.Modules.Catalog.Domain.ReadModels.VendorProducts;

public sealed class VendorProductReadModel
{
    private VendorProductReadModel()
    {
    }
    private VendorProductReadModel(Guid vendorProductId,Guid vendorId,Guid vendorBranchId, Guid productId, string vendorSku,int? minimumQuantity,bool isActive,long sourceVersion,DateTime sourceUpdatedAtUtc,DateTime projectedAtUtc)
    {
        VendorProductId = vendorProductId;
        VendorId = vendorId;
        VendorBranchId = vendorBranchId;
        ProductId = productId;
        VendorSku = vendorSku?.Trim() ?? string.Empty;
        MinimumQuantity = minimumQuantity;
        IsActive = isActive;
        SourceVersion = sourceVersion;
        SourceUpdatedAtUtc = sourceUpdatedAtUtc;
        ProjectedAtUtc = projectedAtUtc;
    }
    public Guid VendorProductId{get;private set;}
    public Guid VendorId{get;private set;}
    public Guid VendorBranchId{get;private set;}
    public Guid ProductId{get;private set;}
    public string VendorSku{get;private set;} = string.Empty;
    public int? MinimumQuantity{get;private set;}
    public bool IsActive{get;private set;}
    public long SourceVersion{get;private set;}
    public DateTime SourceUpdatedAtUtc{get;private set;}
    public DateTime ProjectedAtUtc{get;private set;}

    public static VendorProductReadModel Create(Guid vendorProductId,Guid vendorId,Guid vendorBranchId, Guid productId, string? vendorSku,int? minimumQuantity,bool isActive,long sourceVersion,DateTime sourceUpdatedAtUtc,DateTime projectedAtUtc)
    {
        return new VendorProductReadModel(
            vendorProductId,
            vendorId,
            vendorBranchId,
            productId,
            vendorSku?.Trim() ?? string.Empty,
            minimumQuantity,
            isActive,
            sourceVersion,
            sourceUpdatedAtUtc,
            projectedAtUtc);
    }
    public bool Apply(Guid vendorId,Guid vendorBranchId,Guid productId,string? vendorSku,int? minimumQuantity,bool isActive,long sourceVersion,DateTime sourceUpdatedAtUtc,DateTime projectedAtUtc)
    {
        if (sourceVersion <= SourceVersion)
        {
            return false;
        }

        VendorId = vendorId;
        VendorBranchId = vendorBranchId;
        ProductId = productId;
        VendorSku = vendorSku?.Trim() ?? string.Empty;
        MinimumQuantity = minimumQuantity;
        IsActive = isActive;
        SourceVersion = sourceVersion;
        SourceUpdatedAtUtc = sourceUpdatedAtUtc;
        ProjectedAtUtc = projectedAtUtc;

        return true;
    }
}