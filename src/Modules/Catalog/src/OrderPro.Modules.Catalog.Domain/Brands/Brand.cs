
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.Search;
namespace OrderPro.Modules.Catalog.Domain.Brands;

public sealed class Brand : AggregateRoot<Guid>
{
    private readonly List<Product> _products = [];

    private Brand()
    {
    }

    private Brand(
        Guid id,
        string name,
        string slug,
        DateTime now,
        string? latinName,
        string? imagePath,
        int priority,
        bool isFavourite)
        : base(id)
    {
        Name = name.Trim();
        SearchName = PersianSearchNormalizer.NormalizeCollapsed(name);
        Slug = slug.Trim().ToLowerInvariant();
        LatinName = (latinName ?? string.Empty).Trim();
        ImagePath = (imagePath ?? string.Empty).Trim();
        Priority = priority;
        IsActive = true;
        IsFavourite = isFavourite;
        CreatedAtUtc = now;
    }

    public string Name { get; private set; } = null!;
    public string SearchName { get; private set; } = null!;
    public string Slug { get; private set; } = null!;
    public string LatinName { get; private set; } = null!;
    public string ImagePath { get; private set; } = null!;
    public int Priority { get; private set; }
    public bool IsActive { get; private set; }
    public bool IsFavourite { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];
    public string? OutSourceID { get; private set; }

    public IReadOnlyCollection<Product> Products => _products.AsReadOnly();

    public static Brand Create(
        string name,
        string slug,
        DateTime now,
        string? latinName = null,
        string? imagePath = null,
        int priority = 0,
        bool isFavourite = false) =>
        new(
            Guid.NewGuid(),
            name,
            slug,
            now,
            latinName,
            imagePath,
            priority,
            isFavourite);

    public void Update(
        string name,
        string slug,
        string? latinName,
        string? imagePath,
        int priority,
        bool isActive,
        bool isFavourite,
        string? outSourceId = null)
    {
        Name = name.Trim();
        SearchName = PersianSearchNormalizer.NormalizeCollapsed(name);
        Slug = slug.Trim().ToLowerInvariant();
        Configure(latinName, imagePath, priority, isActive, isFavourite, outSourceId);
    }

    public void Configure(
        string? latinName,
        string? imagePath,
        int priority,
        bool isActive,
        bool isFavourite,
        string? outSourceId = null)
    {
        LatinName = (latinName ?? string.Empty).Trim();
        ImagePath = (imagePath ?? string.Empty).Trim();
        Priority = priority;
        IsActive = isActive;
        IsFavourite = isFavourite;
        if (outSourceId is not null)
        {
            OutSourceID = string.IsNullOrWhiteSpace(outSourceId) ? null : outSourceId.Trim();
        }
    }

    public void Archive() => IsActive = false;
}
