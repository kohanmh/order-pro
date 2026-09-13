using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Domain.Cities;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Domain.Stores;

public sealed class Store : Entity
{
    private readonly List<StoreCategoryMembership> _categoryMemberships = [];
    private readonly List<StoreVendorBranch> _vendorBranches = [];
    private readonly List<StoreAccessGrant> _accessGrants = [];

    private Store()
    {
    }

    private Store(
        Guid id,
        Guid customerId,
        string name,
        string code,
        string phone,
        string? fax,
        string address,
        string postalCode,
        decimal? latitude,
        decimal? longitude,
        int? cityId,
        string tagCode,
        string nfcTagGuid,
        string visitQrCode,
        string description,
        decimal discountPercent,
        bool isActive,
        DateTime createdAt,
        DateTime updatedAt)
    {
        Id = id;
        CustomerId = customerId;
        Name = name;
        Code = code;
        Phone = phone;
        Fax = fax;
        Address = address;
        PostalCode = postalCode;
        Latitude = latitude;
        Longitude = longitude;
        CityId = cityId;
        TagCode = tagCode;
        NfcTagGuid = nfcTagGuid;
        VisitQrCode = visitQrCode;
        Description = description;
        DiscountPercent = discountPercent;
        IsActive = isActive;
        CreatedAt = createdAt;
        UpdatedAt = updatedAt;
    }

    public Guid Id { get; private set; }
    public Guid CustomerId { get; private set; }
    public string Name { get; private set; } = null!;
    public string Code { get; private set; } = null!;
    public string Phone { get; private set; } = null!;
    public string? Fax { get; private set; }
    public string Address { get; private set; } = null!;
    public string PostalCode { get; private set; } = null!;
    public decimal? Latitude { get; private set; }
    public decimal? Longitude { get; private set; }
    public int? CityId { get; private set; }
    public string TagCode { get; private set; } = null!;
    public string NfcTagGuid { get; private set; } = null!;
    public string VisitQrCode { get; private set; } = null!;
    public string Description { get; private set; } = null!;
    public decimal DiscountPercent { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public Customer Customer { get; private set; } = null!;
    public City? City { get; private set; }
    public IReadOnlyCollection<StoreCategoryMembership> CategoryMemberships => _categoryMemberships.AsReadOnly();
    public IReadOnlyCollection<StoreVendorBranch> VendorBranches => _vendorBranches.AsReadOnly();
    public IReadOnlyCollection<StoreAccessGrant> AccessGrants => _accessGrants.AsReadOnly();

    public static Store Create(
        Guid customerId,
        string name,
        string code,
        string phone,
        string address,
        string postalCode,
        string tagCode,
        string nfcTagGuid,
        string visitQrCode,
        DateTime now,
        int? cityId = null,
        string? fax = null,
        decimal? latitude = null,
        decimal? longitude = null,
        string description = "",
        decimal discountPercent = 0)
    {
        return new Store(
            id: Guid.NewGuid(),
            customerId: customerId,
            name: name.Trim(),
            code: code.Trim(),
            phone: phone.Trim(),
            fax: fax?.Trim(),
            address: address.Trim(),
            postalCode: postalCode.Trim(),
            latitude: latitude,
            longitude: longitude,
            cityId: cityId,
            tagCode: tagCode.Trim(),
            nfcTagGuid: nfcTagGuid.Trim(),
            visitQrCode: visitQrCode.Trim(),
            description: description.Trim(),
            discountPercent: discountPercent,
            isActive: true,
            createdAt: now,
            updatedAt: now);
    }

    public void Update(
        string name,
        string code,
        string phone,
        string address,
        string postalCode,
        string tagCode,
        string nfcTagGuid,
        string visitQrCode,
        int? cityId,
        string? fax,
        decimal? latitude,
        decimal? longitude,
        string description,
        decimal discountPercent,
        bool isActive,
        DateTime now)
    {
        Name = name.Trim();
        Code = code.Trim();
        Phone = phone.Trim();
        Fax = fax?.Trim();
        Address = address.Trim();
        PostalCode = postalCode.Trim();
        Latitude = latitude;
        Longitude = longitude;
        CityId = cityId;
        TagCode = tagCode.Trim();
        NfcTagGuid = nfcTagGuid.Trim();
        VisitQrCode = visitQrCode.Trim();
        Description = description.Trim();
        DiscountPercent = discountPercent;
        IsActive = isActive;
        UpdatedAt = now;
    }

    public void SetActive(bool isActive, DateTime now)
    {
        IsActive = isActive;
        UpdatedAt = now;
    }
}
