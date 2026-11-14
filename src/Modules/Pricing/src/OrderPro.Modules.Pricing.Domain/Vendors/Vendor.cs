using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Domain.VendorBranches;

namespace OrderPro.Modules.Pricing.Domain.Vendors;

public sealed class Vendor : Entity
{
    private readonly List<VendorBranch> _branches = [];

    private Vendor()
    {
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;
    public string Code { get; private set; } = null!;
    public string Phone { get; private set; } = null!;
    public string Address { get; private set; } = null!;
    public string EconomicCode { get; private set; } = null!;
    public string ImagePath { get; private set; } = null!;
    public bool IsActive { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public IReadOnlyCollection<VendorBranch> Branches => _branches.AsReadOnly();

    public static Vendor Create(string name, string code, DateTime now)
    {
        var vendor = new Vendor
        {
            Id = Guid.NewGuid(),
            Name = name.Trim(),
            Code = code.Trim().ToUpperInvariant(),
            Phone = string.Empty,
            Address = string.Empty,
            EconomicCode = string.Empty,
            ImagePath = string.Empty,
            IsActive = true,
            CreatedAtUtc = now
        };

        return vendor;
    }

    public void Configure(
        string? phone,
        string? address,
        string? economicCode,
        string? imagePath,
        bool isActive)
    {
        Phone = (phone ?? string.Empty).Trim();
        Address = (address ?? string.Empty).Trim();
        EconomicCode = (economicCode ?? string.Empty).Trim();
        ImagePath = (imagePath ?? string.Empty).Trim();
        IsActive = isActive;
    }

    public void Rename(string name, string code)
    {
        Name = name.Trim();
        Code = code.Trim().ToUpperInvariant();
    }

    public void Archive() => IsActive = false;
}
