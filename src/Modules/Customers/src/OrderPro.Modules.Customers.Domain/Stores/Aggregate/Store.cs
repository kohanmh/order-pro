using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Provinces.Cities;
using OrderPro.Modules.Customers.Domain.Stores.StoreAccessGrants;
using OrderPro.Modules.Customers.Domain.Stores.StoreCategoryMemberships;
using OrderPro.Modules.Customers.Domain.Stores.StoreVendorBranches;

namespace OrderPro.Modules.Customers.Domain.Stores;

public sealed class Store : AggregateRoot<Guid>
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
        string? roleCode,
        DateTime createdAt,
        DateTime updatedAt)
        : base(id)
    {
        CustomerId = customerId;
        Name = name;
        Code = code;
        Phone = phone;
        Fax = fax;
        RoleCode = roleCode;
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
    public string? NfcTagGuid { get; private set; }
    public string? VisitQrCode { get; private set; }
    public string? Description { get; private set; }
    public string? RoleCode { get; private set; }
    public decimal DiscountPercent { get; private set; }
    public bool IsActive { get; private set; }
    public string? RegistrationFingerprint { get; private set; }
    public string? InitialCoverage { get; private set; }

    public void RecordRegistration(string fingerprint, string coverage)
    {
        RegistrationFingerprint = fingerprint;
        InitialCoverage = coverage;
    }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }
    public byte[] RowVersion { get; private set; } = null!;

    public Customer Customer { get; private set; } = null!;
    public City? City { get; private set; }
    public IReadOnlyCollection<StoreCategoryMembership> CategoryMemberships => _categoryMemberships.AsReadOnly();
    public IReadOnlyCollection<StoreVendorBranch> VendorBranches => _vendorBranches.AsReadOnly();
    public IReadOnlyCollection<StoreAccessGrant> AccessGrants => _accessGrants.AsReadOnly();

    public static Result<Store> Create(
        Guid customerId,
        string name,
        string code,
        DateTime now,
        string? phone = null,
        string? address = null,
        string? postalCode = null,
        string? tagCode = null,
        string? nfcTagGuid = null,
        string? visitQrCode = null,
        int? cityId = null,
        string? fax = null,
        decimal? latitude = null,
        decimal? longitude = null,
        string? description = null,
        string? roleCode = null,
        decimal discountPercent = 0,
        bool isActive = true) =>
        Create(
            Guid.NewGuid(),
            customerId,
            name,
            code,
            now,
            phone,
            address,
            postalCode,
            tagCode,
            nfcTagGuid,
            visitQrCode,
            cityId,
            fax,
            latitude,
            longitude,
            description,
            roleCode,
            discountPercent,
            isActive);

    public static Result<Store> Create(
        Guid id,
        Guid customerId,
        string name,
        string code,
        DateTime now,
        string? phone = null,
        string? address = null,
        string? postalCode = null,
        string? tagCode = null,
        string? nfcTagGuid = null,
        string? visitQrCode = null,
        int? cityId = null,
        string? fax = null,
        decimal? latitude = null,
        decimal? longitude = null,
        string? description = null,
        string? roleCode = null,
        decimal discountPercent = 0,
        bool isActive = true)
    {
        if (id == Guid.Empty || customerId == Guid.Empty)
        {
            return Result.Failure<Store>(StoreErrors.CustomerNotFound);
        }

        if (string.IsNullOrWhiteSpace(code))
        {
            return Result.Failure<Store>(StoreErrors.CodeRequired);
        }

        var store = new Store(
            id: id,
            customerId: customerId,
            name: name.Trim(),
            code: code.Trim(),
            phone: (phone ?? string.Empty).Trim(),
            fax: fax?.Trim(),
            address: (address ?? string.Empty).Trim(),
            postalCode: (postalCode ?? string.Empty).Trim(),
            latitude: latitude,
            longitude: longitude,
            cityId: cityId,
            tagCode: (tagCode ?? string.Empty).Trim(),
            nfcTagGuid: (nfcTagGuid ?? string.Empty).Trim(),
            visitQrCode: (visitQrCode ?? string.Empty).Trim(),
            description: (description ?? string.Empty).Trim(),
            discountPercent: decimal.Round(discountPercent, 2, MidpointRounding.ToEven),
            isActive: isActive,
            roleCode: NormalizeRoleCode(roleCode),
            createdAt: now,
            updatedAt: now);

        Result configured = store.Configure(
            phone,
            fax,
            address,
            postalCode,
            latitude,
            longitude,
            cityId,
            tagCode,
            nfcTagGuid,
            visitQrCode,
            description,
            roleCode,
            discountPercent,
            isActive,
            now);

        return configured.IsFailure ? Result.Failure<Store>(configured.Error) : store;
    }

    public Result Configure(
        string? phone,
        string? fax,
        string? address,
        string? postalCode,
        decimal? latitude,
        decimal? longitude,
        int? cityId,
        string? tagCode,
        string? nfcTagGuid,
        string? visitQrCode,
        string? description,
        string? roleCode,
        decimal discountPercent,
        bool isActive,
        DateTime now,
        Guid? customerId = null)
    {
        if (customerId == Guid.Empty)
        {
            return Result.Failure(StoreErrors.CustomerNotFound);
        }

        if (latitude is < -90 or > 90)
        {
            return Result.Failure(StoreErrors.InvalidLatitude);
        }

        if (longitude is < -180 or > 180)
        {
            return Result.Failure(StoreErrors.InvalidLongitude);
        }

        if (discountPercent is < 0 or > 100)
        {
            return Result.Failure(StoreErrors.InvalidDiscountPercent);
        }

        if (customerId is Guid ownerId)
        {
            CustomerId = ownerId;
        }

        Phone = (phone ?? string.Empty).Trim();
        Fax = fax?.Trim();
        Address = (address ?? string.Empty).Trim();
        PostalCode = (postalCode ?? string.Empty).Trim();
        Latitude = latitude;
        Longitude = longitude;
        CityId = cityId;
        TagCode = (tagCode ?? string.Empty).Trim();
        NfcTagGuid = (nfcTagGuid ?? string.Empty).Trim();
        VisitQrCode = (visitQrCode ?? string.Empty).Trim();
        Description = (description ?? string.Empty).Trim();
        RoleCode = NormalizeRoleCode(roleCode);
        DiscountPercent = decimal.Round(discountPercent, 2, MidpointRounding.ToEven);
        IsActive = isActive;
        UpdatedAt = now;

        return Result.Success();
    }

    private static string? NormalizeRoleCode(string? roleCode)
    {
        if (string.IsNullOrWhiteSpace(roleCode))
        {
            return null;
        }

        var normalized = new System.Text.StringBuilder(roleCode.Length);
        foreach (char source in roleCode.Trim())
        {
            string mapped = PersianSearchText.NormalizeCollapsed(source.ToString());
            if (mapped.Length > 0)
            {
                normalized.Append(mapped);
            }
        }

        string result = normalized.ToString();
        return result.Length == 0 ? null : result;
    }

    public void UpdateIdentity(string name, string code)
    {
        Name = name.Trim();
        Code = code.Trim();
    }

    public Result AssignCustomer(Guid customerId)
    {
        if (customerId == Guid.Empty)
        {
            return Result.Failure(StoreErrors.CustomerNotFound);
        }

        CustomerId = customerId;
        return Result.Success();
    }

    public void ReplaceCategories(IReadOnlyList<Guid> categoryIds)
    {
        var desired = categoryIds
        .Where(x => x != Guid.Empty)
        .Distinct()
        .ToHashSet();

        _categoryMemberships.RemoveAll(x => !desired.Contains(x.CategoryId));

        var existing = _categoryMemberships
            .Select(x => x.CategoryId)
            .ToHashSet();

        foreach (Guid categoryId in desired)
        {
            if (existing.Add(categoryId))
            {
                _categoryMemberships.Add(StoreCategoryMembership.Create(Id, categoryId));
            }
        }
    }

    public Result SetActive(bool isActive, DateTime now)
    {
        if (IsActive == isActive)
        {
            return Result.Success();
        }

        IsActive = isActive;
        UpdatedAt = now;
        return Result.Success();
    }
}

