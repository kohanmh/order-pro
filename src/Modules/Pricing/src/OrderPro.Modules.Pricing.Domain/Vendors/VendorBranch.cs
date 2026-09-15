using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Domain.VendorProducts;

namespace OrderPro.Modules.Pricing.Domain.Vendors;

public sealed class VendorBranch : Entity
{
    private readonly List<VendorBranchMethodRestriction> _methodRestrictions = [];
    private readonly List<VendorProduct> _vendorProducts = [];

    private VendorBranch()
    {
    }

    public Guid Id { get; private set; }
    public Guid VendorId { get; private set; }
    public string Name { get; private set; } = null!;
    public string Code { get; private set; } = null!;
    public string Phone { get; private set; } = null!;
    public string Address { get; private set; } = null!;
    public bool IsActive { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public Vendor Vendor { get; private set; } = null!;
    public IReadOnlyCollection<VendorBranchMethodRestriction> MethodRestrictions => _methodRestrictions.AsReadOnly();
    public IReadOnlyCollection<VendorProduct> VendorProducts => _vendorProducts.AsReadOnly();

    public static Result<VendorBranch> Create(Guid vendorId, string name, string code)
    {
        if (vendorId == Guid.Empty)
        {
            return Result.Failure<VendorBranch>(VendorBranchErrors.VendorRequired);
        }

        var branch = new VendorBranch
        {
            Id = Guid.NewGuid(),
            VendorId = vendorId,
            Name = name.Trim(),
            Code = code.Trim().ToUpperInvariant(),
            Phone = string.Empty,
            Address = string.Empty,
            IsActive = true
        };

        return branch;
    }

    public void Configure(string? phone, string? address, bool isActive)
    {
        Phone = (phone ?? string.Empty).Trim();
        Address = (address ?? string.Empty).Trim();
        IsActive = isActive;
    }

    public void ReplaceMethodRestrictions(
        IReadOnlyList<Guid> paymentMethodIds,
        IReadOnlyList<Guid> deliveryMethodIds)
    {
        _methodRestrictions.Clear();
        foreach (Guid methodId in paymentMethodIds.Where(x => x != Guid.Empty).Distinct())
        {
            Result<VendorBranchMethodRestriction> restriction =
                VendorBranchMethodRestriction.Create(Id, BranchMethodKind.Payment, methodId);
            if (restriction.IsSuccess)
            {
                _methodRestrictions.Add(restriction.Value);
            }
        }

        foreach (Guid methodId in deliveryMethodIds.Where(x => x != Guid.Empty).Distinct())
        {
            Result<VendorBranchMethodRestriction> restriction =
                VendorBranchMethodRestriction.Create(Id, BranchMethodKind.Delivery, methodId);
            if (restriction.IsSuccess)
            {
                _methodRestrictions.Add(restriction.Value);
            }
        }
    }

    public void Rename(string name, string code)
    {
        Name = name.Trim();
        Code = code.Trim().ToUpperInvariant();
    }

    public void Archive() => IsActive = false;
}
