
using OrderPro.Modules.Catalog.Domain.Categories.CategoryMethodRestrictions;
using OrderPro.Modules.Catalog.Domain.HomepageSections;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.Products.ProductCategoryMemberships;
using OrderPro.Modules.Catalog.Domain.Search;
using OrderPro.Modules.Catalog.Domain.TaxRates;
namespace OrderPro.Modules.Catalog.Domain.Categories;

public sealed class Category : AggregateRoot<Guid>
{
    private readonly List<Category> _children = [];
    private readonly List<ProductCategoryMembership> _productMemberships = [];
    private readonly List<CategoryMethodRestriction> _methodRestrictions = [];
    private readonly List<HomepageSection> _homepageSections = [];

    private Category()
    {
    }

    private Category(
        Guid id,
        string name,
        string slug,
        Guid? parentId,
        DateTime now)
        : base(id)
    {
        Name = name.Trim();
        SearchName = PersianSearchNormalizer.NormalizeCollapsed(name);
        Slug = slug.Trim().ToLowerInvariant();
        ParentId = parentId;
        ImagePath = string.Empty;
        IsActive = true;
        CreatedAtUtc = now;
    }

    public string Name { get; private set; } = null!;
    public string SearchName { get; private set; } = null!;
    public string Slug { get; private set; } = null!;
    public Guid? ParentId { get; private set; }
    public string ImagePath { get; private set; } = null!;
    public int SortOrder { get; private set; }
    public Guid? TaxRateId { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public Category? Parent { get; private set; }
    public TaxRate? TaxRate { get; private set; }
    public IReadOnlyCollection<Category> Children => _children.AsReadOnly();
    public IReadOnlyCollection<ProductCategoryMembership> ProductMemberships => _productMemberships.AsReadOnly();
    public IReadOnlyCollection<CategoryMethodRestriction> MethodRestrictions => _methodRestrictions.AsReadOnly();
    public IReadOnlyCollection<HomepageSection> HomepageSections => _homepageSections.AsReadOnly();

    public static Result<Category> Create(
        string name,
        string slug,
        Guid? parentId,
        DateTime now) =>
        Create(Guid.NewGuid(), name, slug, parentId, now);

    public static Result<Category> Create(
        Guid id,
        string name,
        string slug,
        Guid? parentId,
        DateTime now)
    {
        if (id == Guid.Empty)
        {
            return Result.Failure<Category>(CategoryErrors.IdRequired);
        }

        if (parentId == id)
        {
            return Result.Failure<Category>(CategoryErrors.SelfParent);
        }

        return new Category(id, name, slug, parentId, now);
    }

    public Result Update(
        string name,
        string slug,
        Guid? parentId,
        IReadOnlySet<Guid> descendants,
        string? imagePath,
        int sortOrder,
        Guid? taxRateId,
        bool isActive)
    {
        Result configured = Configure(parentId, descendants, imagePath, sortOrder, taxRateId, isActive);
        if (configured.IsFailure)
        {
            return configured;
        }

        Name = name.Trim();
        SearchName = PersianSearchNormalizer.NormalizeCollapsed(name);
        Slug = slug.Trim().ToLowerInvariant();
        return Result.Success();
    }

    public Result Configure(
        Guid? parentId,
        IReadOnlySet<Guid> descendants,
        string? imagePath,
        int sortOrder,
        Guid? taxRateId,
        bool isActive)
    {
        if (parentId == Id)
        {
            return Result.Failure(CategoryErrors.SelfParent);
        }

        if (parentId.HasValue && descendants.Contains(parentId.Value))
        {
            return Result.Failure(CategoryErrors.ParentCycle);
        }

        ParentId = parentId;
        ImagePath = (imagePath ?? string.Empty).Trim();
        SortOrder = sortOrder;
        TaxRateId = taxRateId;
        IsActive = isActive;
        return Result.Success();
    }

    public void ReplaceMethodRestrictions(
        IReadOnlyList<Guid> paymentMethodIds,
        IReadOnlyList<Guid> deliveryMethodIds)
    {
        _methodRestrictions.Clear();
        foreach (Guid methodId in paymentMethodIds.Where(x => x != Guid.Empty).Distinct())
        {
            _methodRestrictions.Add(CategoryMethodRestriction.Create(Id, CatalogMethodKind.Payment, methodId));
        }

        foreach (Guid methodId in deliveryMethodIds.Where(x => x != Guid.Empty).Distinct())
        {
            _methodRestrictions.Add(CategoryMethodRestriction.Create(Id, CatalogMethodKind.Delivery, methodId));
        }
    }

    public void Archive() => IsActive = false;
}
