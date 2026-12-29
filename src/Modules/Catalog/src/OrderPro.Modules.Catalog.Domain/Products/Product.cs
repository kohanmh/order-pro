
using OrderPro.Modules.Catalog.Domain.Brands;
using OrderPro.Modules.Catalog.Domain.HomepageSections.HomepageSectionProducts;
using OrderPro.Modules.Catalog.Domain.Products.ProductAudienceRestrictions;
using OrderPro.Modules.Catalog.Domain.Products.ProductCategoryMemberships;
using OrderPro.Modules.Catalog.Domain.Products.ProductImages;
using OrderPro.Modules.Catalog.Domain.Search;
using OrderPro.Modules.Catalog.Domain.TaxRates;
using OrderPro.Modules.Catalog.Domain.WishlistItems;
namespace OrderPro.Modules.Catalog.Domain.Products;

public sealed class Product : AggregateRoot<Guid>
{
    public const decimal MaxBasePrice = 9_999_999_999_999.99m;

    private readonly List<ProductCategoryMembership> _categoryMemberships = [];
    private readonly List<ProductAudienceRestriction> _audienceRestrictions = [];
    private readonly List<ProductImage> _images = [];
    private readonly List<WishlistItem> _wishlistItems = [];
    private readonly List<HomepageSectionProduct> _homepageSectionProducts = [];

    private Product()
    {
    }

    private Product(
        Guid id,
        string name,
        string slug,
        string sku,
        ProductUnit unit,
        int minimum,
        int maximum,
        int packSize,
        int piecesPerCarton,
        decimal basePrice,
        DateTime now,
        Guid? vendorId)
        : base(id)
    {
        Name = name.Trim();
        Slug = slug.Trim().ToLowerInvariant();
        Sku = sku.Trim().ToUpperInvariant();
        Barcode = string.Empty;
        Description = string.Empty;
        Unit = unit;
        MinOrderQuantity = minimum;
        MaxOrderQuantity = maximum;
        PackSize = packSize;
        PiecesPerCarton = piecesPerCarton;
        BasePrice = decimal.Round(basePrice, 2, MidpointRounding.ToEven);
        VendorID = vendorId;
        SearchName = PersianSearchNormalizer.NormalizeCollapsed(name);
        IsActive = true;
        CreatedAtUtc = now;
        UpdatedAtUtc = now;
    }

    public string Name { get; private set; } = null!;
    public string Slug { get; private set; } = null!;
    public string Sku { get; private set; } = null!;
    public string Barcode { get; private set; } = null!;
    public Guid? BrandId { get; private set; }
    public Guid? TaxRateId { get; private set; }
    public string? Description { get; private set; } = null!;
    public ProductUnit Unit { get; private set; }
    public int MinOrderQuantity { get; private set; }
    public int MaxOrderQuantity { get; private set; }
    public int PackSize { get; private set; }
    public int PiecesPerCarton { get; private set; }
    public decimal BasePrice { get; private set; }
    public bool IsActive { get; private set; }
    public bool IsFeatured { get; private set; }
    public int SortOrder { get; private set; }
    public string SearchName { get; private set; } = null!;
    public string? OutsourceId { get; private set; }
    public Guid? VendorID { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public int FirstValidOrderQuantity => FirstPackMultiple(MinOrderQuantity, PackSize);
    public decimal PackPrice => BasePrice * PackSize;

    public Brand? Brand { get; private set; }
    public TaxRate? TaxRate { get; private set; }
    public IReadOnlyCollection<ProductCategoryMembership> CategoryMemberships => _categoryMemberships.AsReadOnly();
    public IReadOnlyCollection<ProductAudienceRestriction> AudienceRestrictions => _audienceRestrictions.AsReadOnly();
    public IReadOnlyCollection<ProductImage> Images => _images.AsReadOnly();
    public IReadOnlyCollection<WishlistItem> WishlistItems => _wishlistItems.AsReadOnly();
    public IReadOnlyCollection<HomepageSectionProduct> HomepageSectionProducts => _homepageSectionProducts.AsReadOnly();

    public static Result<Product> Create(
        string name,
        string slug,
        string sku,
        ProductUnit unit,
        int minimum,
        int maximum,
        int packSize,
        int piecesPerCarton,
        decimal basePrice,
        DateTime now,
        Guid? vendorId = null)
    {
        if (vendorId == Guid.Empty)
        {
            return Result.Failure<Product>(ProductErrors.InvalidVendorId);
        }

        Result rules = ValidateOrderRules(minimum, maximum, packSize, piecesPerCarton, basePrice);
        if (rules.IsFailure)
        {
            return Result.Failure<Product>(rules.Error);
        }

        return new Product(
            Guid.NewGuid(),
            name,
            slug,
            sku,
            unit,
            minimum,
            maximum,
            packSize,
            piecesPerCarton,
            basePrice,
            now,
            vendorId);
    }

    public Result AssignVendorIfMissing(Guid vendorId)
    {
        if (vendorId == Guid.Empty)
        {
            return Result.Failure(ProductErrors.InvalidVendorId);
        }

        if (VendorID is Guid currentVendor)
        {
            return currentVendor == vendorId
                ? Result.Success()
                : Result.Failure(ProductErrors.VendorChangeNotAllowed);
        }

        VendorID = vendorId;
        return Result.Success();
    }

    public Result Configure(
        string name,
        string slug,
        string sku,
        string? barcode,
        Guid? brandId,
        Guid? taxRateId,
        string? description,
        ProductUnit unit,
        int minimum,
        int maximum,
        int packSize,
        int piecesPerCarton,
        decimal basePrice,
        bool isActive,
        bool isFeatured,
        int sortOrder,
        string? outsourceId,
        DateTime now)
    {
        Result rules = ValidateOrderRules(minimum, maximum, packSize, piecesPerCarton, basePrice);
        if (rules.IsFailure)
        {
            return rules;
        }

        Result categoryRule = ProductCategoryGuard.RequireCategoryWhenActive(isActive, _categoryMemberships.Count);
        if (categoryRule.IsFailure)
        {
            return categoryRule;
        }

        Name = name.Trim();
        Slug = slug.Trim().ToLowerInvariant();
        Sku = sku.Trim();
        Barcode = (barcode ?? string.Empty).Trim();
        BrandId = brandId;
        TaxRateId = taxRateId;
        Description = (description ?? string.Empty).Trim();
        Unit = unit;
        MinOrderQuantity = minimum;
        MaxOrderQuantity = maximum;
        PackSize = packSize;
        PiecesPerCarton = piecesPerCarton;
        BasePrice = decimal.Round(basePrice, 2, MidpointRounding.ToEven);
        IsActive = isActive;
        IsFeatured = isFeatured;
        SortOrder = sortOrder;
        SearchName = PersianSearchNormalizer.NormalizeCollapsed(name);
        OutsourceId = string.IsNullOrWhiteSpace(outsourceId) ? null : outsourceId.Trim();
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result SetActive(bool isActive, DateTime now)
    {
        if (IsActive == isActive)
        {
            return Result.Success();
        }

        Result categoryRule = ProductCategoryGuard.RequireCategoryWhenActive(isActive, _categoryMemberships.Count);
        if (categoryRule.IsFailure)
        {
            return categoryRule;
        }

        IsActive = isActive;
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public void Archive(DateTime now)
    {
        IsActive = false;
        UpdatedAtUtc = now;
    }

    public void RebuildSearchName(DateTime now)
    {
        SearchName = PersianSearchNormalizer.NormalizeCollapsed(Name);
        UpdatedAtUtc = now;
    }

    public bool AcceptsOrderQuantity(int quantity) =>
        quantity >= MinOrderQuantity
        && (MaxOrderQuantity == 0 || quantity <= MaxOrderQuantity)
        && quantity % PackSize == 0;

    public static int FirstPackMultiple(int minimum, int packSize)
    {
        int effectivePackSize = Math.Max(1, packSize);
        return (minimum + effectivePackSize - 1) / effectivePackSize * effectivePackSize;
    }

    public Result AddImage(string imagePath, string? altText, bool isPrimary, int sortOrder)
    {
        if (string.IsNullOrWhiteSpace(imagePath))
        {
            return Result.Failure(ProductImageErrors.InvalidImagePath);
        }

        string path = imagePath.Trim();
        if (HasImagePath(path, excludeId: null))
        {
            return Result.Failure(ProductImageErrors.DuplicateImagePath);
        }

        if (isPrimary)
        {
            foreach (ProductImage image in _images)
            {
                image.ClearPrimary();
            }
        }

        _images.Add(ProductImage.Create(Id, path, altText, isPrimary, sortOrder));
        return Result.Success();
    }

    public Result UpdateImage(Guid imageId, string imagePath, string? altText, bool isPrimary, int sortOrder)
    {
        ProductImage? image = _images.FirstOrDefault(item => item.Id == imageId && !item.IsArchived);
        if (image is null)
        {
            return Result.Failure(ProductImageErrors.NotFound(imageId));
        }

        if (string.IsNullOrWhiteSpace(imagePath))
        {
            return Result.Failure(ProductImageErrors.InvalidImagePath);
        }

        string path = imagePath.Trim();
        if (HasImagePath(path, imageId))
        {
            return Result.Failure(ProductImageErrors.DuplicateImagePath);
        }

        if (isPrimary)
        {
            foreach (ProductImage other in _images)
            {
                if (other.Id != image.Id)
                {
                    other.ClearPrimary();
                }
            }
        }

        image.Update(path, altText, isPrimary, sortOrder);
        return Result.Success();
    }

    public Result ArchiveImage(Guid imageId)
    {
        ProductImage? image = _images.FirstOrDefault(item => item.Id == imageId && !item.IsArchived);
        if (image is null)
        {
            return Result.Failure(ProductImageErrors.NotFound(imageId));
        }

        image.Archive();
        return Result.Success();
    }

    public Result SyncImages(IReadOnlyList<ProductImageSync> items)
    {
        var keepIds = items
            .Where(item => item.Id is Guid id && id != Guid.Empty)
            .Select(item => item.Id!.Value)
            .ToHashSet();

        foreach (ProductImage image in _images.Where(item => !item.IsArchived && !keepIds.Contains(item.Id)).ToArray())
        {
            image.Archive();
        }

        foreach (ProductImageSync item in items)
        {
            Result result = item.Id is Guid id && id != Guid.Empty
                ? UpdateImage(id, item.ImagePath, item.AltText, item.IsPrimary, item.SortOrder)
                : AddImage(item.ImagePath, item.AltText, item.IsPrimary, item.SortOrder);
            if (result.IsFailure)
            {
                return result;
            }
        }

        return Result.Success();
    }

    public void ReplaceCategoryMemberships(IReadOnlyList<Guid> categoryIds)
    {
        var desired = categoryIds
        .Where(x => x != Guid.Empty)
        .ToHashSet();

        _categoryMemberships.RemoveAll(x => !desired.Contains(x.CategoryId));

        var existing = _categoryMemberships
            .Select(x => x.CategoryId)
            .ToHashSet();

        foreach (Guid categoryId in desired)
        {
            if (existing.Add(categoryId))
            {
                _categoryMemberships.Add(ProductCategoryMembership.Create(Id, categoryId));
            }
        }
    }

    public void ReplaceAudienceRestrictions(
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds)
    {
        HashSet<(CatalogAudienceKind Kind, Guid AudienceId)> desired = [];

        foreach (Guid id in customerCategoryIds.Where(x => x != Guid.Empty).Distinct())
        {
            desired.Add((CatalogAudienceKind.CustomerCategory, id));
        }

        foreach (Guid id in storeCategoryIds.Where(x => x != Guid.Empty).Distinct())
        {
            desired.Add((CatalogAudienceKind.StoreCategory, id));
        }

        _audienceRestrictions.RemoveAll(x => !desired.Contains((x.Kind, x.AudienceId)));

        var existing = _audienceRestrictions
            .Select(x => (x.Kind, x.AudienceId))
            .ToHashSet();

        foreach ((CatalogAudienceKind kind, Guid audienceId) in desired)
        {
            if (existing.Add((kind, audienceId)))
            {
                _audienceRestrictions.Add(ProductAudienceRestriction.Create(Id, kind, audienceId));
            }
        }
    }

    private static Result ValidateOrderRules(
        int minimum,
        int maximum,
        int packSize,
        int piecesPerCarton,
        decimal basePrice)
    {
        if (minimum < 1)
        {
            return Result.Failure(ProductErrors.InvalidMinimumQuantity);
        }

        if (maximum < 0)
        {
            return Result.Failure(ProductErrors.InvalidMaximumQuantity);
        }

        if (packSize < 1)
        {
            return Result.Failure(ProductErrors.InvalidPackSize);
        }

        if (piecesPerCarton < 0)
        {
            return Result.Failure(ProductErrors.InvalidPiecesPerCarton);
        }

        if (basePrice < 0)
        {
            return Result.Failure(ProductErrors.InvalidBasePrice);
        }

        if (decimal.Round(basePrice, 2, MidpointRounding.ToEven) > MaxBasePrice)
        {
            return Result.Failure(ProductErrors.BasePriceTooLarge);
        }

        if (maximum > 0 && maximum < minimum)
        {
            return Result.Failure(ProductErrors.MaximumBelowMinimum);
        }

        if (maximum > 0 && FirstPackMultiple(minimum, packSize) > maximum)
        {
            return Result.Failure(ProductErrors.NoPackMultipleInRange);
        }

        return Result.Success();
    }

    private bool HasImagePath(string path, Guid? excludeId) =>
        _images.Any(image =>
            !image.IsArchived
            && (excludeId is null || image.Id != excludeId)
            && string.Equals(image.ImagePath, path, StringComparison.OrdinalIgnoreCase));
}
