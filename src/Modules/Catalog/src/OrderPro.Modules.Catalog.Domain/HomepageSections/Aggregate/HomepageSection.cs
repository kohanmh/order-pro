
using OrderPro.Modules.Catalog.Domain.Categories;
using OrderPro.Modules.Catalog.Domain.HomepageSections.HomepageAudienceRestrictions;
using OrderPro.Modules.Catalog.Domain.HomepageSections.HomepageSectionProducts;
namespace OrderPro.Modules.Catalog.Domain.HomepageSections;

public sealed class HomepageSection : AggregateRoot<Guid>
{
    private readonly List<HomepageSectionProduct> _products = [];
    private readonly List<HomepageAudienceRestriction> _audienceRestrictions = [];

    private HomepageSection()
    {
    }

    private HomepageSection(
        Guid id,
        string title,
        HomepageDisplayType displayType,
        int maxProducts,
        DateTime now)
        : base(id)
    {
        Title = title.Trim();
        DisplayType = displayType;
        MaxProducts = maxProducts;
        IsActive = true;
        CreatedAtUtc = now;
        UpdatedAtUtc = now;
    }

    public string Title { get; private set; } = null!;
    public HomepageDisplayType DisplayType { get; private set; }
    public Guid? CategoryId { get; private set; }
    public int SortOrder { get; private set; }
    public int MaxProducts { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime? StartsAtUtc { get; private set; }
    public DateTime? EndsAtUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public Category? Category { get; private set; }
    public IReadOnlyCollection<HomepageSectionProduct> Products => _products.AsReadOnly();
    public IReadOnlyCollection<HomepageAudienceRestriction> AudienceRestrictions => _audienceRestrictions.AsReadOnly();

    public static Result<HomepageSection> Create(
        string title,
        HomepageDisplayType displayType,
        int maxProducts,
        DateTime now)
    {
        if (maxProducts < 1)
        {
            return Result.Failure<HomepageSection>(HomepageSectionErrors.InvalidMaxProducts);
        }

        return new HomepageSection(Guid.NewGuid(), title, displayType, maxProducts, now);
    }

    public Result Update(
        string title,
        HomepageDisplayType displayType,
        int maxProducts,
        Guid? categoryId,
        int sortOrder,
        bool isActive,
        DateTime? startsAtUtc,
        DateTime? endsAtUtc,
        DateTime now)
    {
        if (maxProducts < 1)
        {
            return Result.Failure(HomepageSectionErrors.InvalidMaxProducts);
        }

        Result configured = Configure(categoryId, sortOrder, isActive, startsAtUtc, endsAtUtc, now);
        if (configured.IsFailure)
        {
            return configured;
        }

        Title = title.Trim();
        DisplayType = displayType;
        MaxProducts = maxProducts;
        return Result.Success();
    }

    public Result Configure(
        Guid? categoryId,
        int sortOrder,
        bool isActive,
        DateTime? startsAtUtc,
        DateTime? endsAtUtc,
        DateTime now)
    {
        if (startsAtUtc.HasValue && endsAtUtc.HasValue && endsAtUtc < startsAtUtc)
        {
            return Result.Failure(HomepageSectionErrors.ReversedSchedule);
        }

        CategoryId = categoryId;
        SortOrder = sortOrder;
        IsActive = isActive;
        StartsAtUtc = startsAtUtc;
        EndsAtUtc = endsAtUtc;
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result SetActive(bool isActive, DateTime now)
    {
        if (IsActive == isActive)
        {
            return Result.Success();
        }

        IsActive = isActive;
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public void Archive(DateTime now) => SetActive(false, now);

    /// <summary>
    /// Evaluates only the configured publication window. The operator's active switch is
    /// intentionally independent so previews and administration can inspect a scheduled
    /// section without silently changing the meaning of its schedule.
    /// </summary>
    public bool IsRunning(DateTime now) =>
        (!StartsAtUtc.HasValue || now >= StartsAtUtc.Value)
        && (!EndsAtUtc.HasValue || now <= EndsAtUtc.Value);

    public void ReplaceProducts(IReadOnlyList<(Guid ProductId, int SortOrder)> products)
    {
        _products.Clear();
        foreach ((Guid productId, int sortOrder) in products.Where(x => x.ProductId != Guid.Empty))
        {
            _products.Add(HomepageSectionProduct.Create(Id, productId, sortOrder));
        }
    }

    public void ReplaceAudienceRestrictions(
        IReadOnlyList<(HomepageAudienceKind Kind, Guid AudienceId)> restrictions)
    {
        _audienceRestrictions.Clear();
        foreach ((HomepageAudienceKind kind, Guid audienceId) in restrictions.Where(x => x.AudienceId != Guid.Empty))
        {
            _audienceRestrictions.Add(HomepageAudienceRestriction.Create(Id, kind, audienceId));
        }
    }
}
