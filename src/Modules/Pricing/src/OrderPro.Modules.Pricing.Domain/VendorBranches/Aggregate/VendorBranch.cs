using OrderPro.Modules.Pricing.Domain.VendorBranches.VendorBranchMethodRestrictions;
using OrderPro.Modules.Pricing.Domain.VendorProducts;
using OrderPro.Modules.Pricing.Domain.Vendors;

namespace OrderPro.Modules.Pricing.Domain.VendorBranches;

public sealed class VendorBranch : AggregateRoot<Guid>
{
    private readonly List<VendorBranchMethodRestriction> _methodRestrictions = [];
    private readonly List<VendorProduct> _vendorProducts = [];

    private VendorBranch()
    {
    }
    private VendorBranch(Guid id, Guid vendorId, string name, string code) : base(id)
    {
        VendorId = vendorId;
        Name = name.Trim();
        Code = code.Trim().ToUpperInvariant();
        Phone = string.Empty;
        Address = string.Empty;
        IsActive = true;
    }

    public Guid VendorId { get; private set; }
    public string Name { get; private set; } = null!;
    public string Code { get; private set; } = null!;
    public string Phone { get; private set; } = null!;
    public string Address { get; private set; } = null!;
    public bool IsActive { get; private set; }
    public string? CoverageDraft { get; private set; }
    public string? PublishedCoverage { get; private set; }
    public string? PublishedCoverageWkt { get; private set; }
    public DateTime? CoveragePublishedAtUtc { get; private set; }
    public Guid? CoveragePublishedBy { get; private set; }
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

        var branch = new VendorBranch(Guid.NewGuid(), vendorId, name, code);

        return branch;
    }

    public void Configure(string? phone, string? address, bool isActive)
    {
        Phone = (phone ?? string.Empty).Trim();
        Address = (address ?? string.Empty).Trim();
        IsActive = isActive;
    }

    public Result ReassignVendor(Guid vendorId)
    {
        if (vendorId == Guid.Empty)
        {
            return Result.Failure(VendorBranchErrors.VendorRequired);
        }

        return vendorId == VendorId
            ? Result.Success()
            : Result.Failure(VendorBranchErrors.VendorChangeNotAllowed);
    }

    public void ReplaceMethodRestrictions(
        IReadOnlyList<Guid> paymentMethodIds,
        IReadOnlyList<Guid> deliveryMethodIds)
    {
        HashSet<(BranchMethodKind Kind, Guid MethodId)> desired = [];
        foreach (Guid methodId in paymentMethodIds.Where(id => id != Guid.Empty).Distinct())
        {
            desired.Add((BranchMethodKind.Payment, methodId));
        }

        foreach (Guid methodId in deliveryMethodIds.Where(id => id != Guid.Empty).Distinct())
        {
            desired.Add((BranchMethodKind.Delivery, methodId));
        }

        _methodRestrictions.RemoveAll(item => !desired.Contains((item.Kind, item.MethodId)));

        var existing = _methodRestrictions
            .Select(item => (item.Kind, item.MethodId))
            .ToHashSet();

        foreach ((BranchMethodKind kind, Guid methodId) in desired)
        {
            if (!existing.Add((kind, methodId)))
            {
                continue;
            }

            Result<VendorBranchMethodRestriction> restriction =
                VendorBranchMethodRestriction.Create(Id, kind, methodId);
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

    public void SaveCoverageDraft(string vertices) => CoverageDraft = vertices;

    public void PublishCoverage(string vertices, string wkt, Guid actor, DateTime now)
    {
        CoverageDraft = null;
        PublishedCoverage = vertices;
        PublishedCoverageWkt = wkt;
        CoveragePublishedAtUtc = now;
        CoveragePublishedBy = actor;
    }
}
