
using OrderPro.Modules.Engagement.Domain.Banners.BannerCustomerCategories;
using OrderPro.Modules.Engagement.Domain.Banners.BannerCustomers;
namespace OrderPro.Modules.Engagement.Domain.Banners;

public sealed class Banner : AggregateRoot<Guid>
{
    private readonly List<BannerCustomer> _customers = [];
    private readonly List<BannerCustomerCategory> _customerCategories = [];

    private Banner()
    {
    }

    private Banner(
        Guid id,
        string title,
        string objectKey,
        string targetPath,
        int sort,
        DateTime? start,
        DateTime? end,
        DateTime now)
        : base(id)
    {
        Title = (title ?? string.Empty).Trim();
        MediaObjectKey = objectKey.Trim();
        TargetPath = (targetPath ?? string.Empty).Trim();
        SortOrder = sort;
        IsActive = true;
        StartsAtUtc = start;
        EndsAtUtc = end;
        CreatedAtUtc = now;
        UpdatedAtUtc = now;
    }

    public string Title { get; private set; } = null!;
    public string MediaObjectKey { get; private set; } = null!;
    public string? TargetPath { get; private set; }
    public int SortOrder { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTime? StartsAtUtc { get; private set; }
    public DateTime? EndsAtUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public IReadOnlyCollection<BannerCustomer> Customers => _customers.AsReadOnly();
    public IReadOnlyCollection<BannerCustomerCategory> CustomerCategories => _customerCategories.AsReadOnly();

    public static Result<Banner> Create(
        string title,
        string objectKey,
        string targetPath,
        int sort,
        DateTime? start,
        DateTime? end,
        DateTime now,
        IReadOnlyList<Guid>? customerIds = null,
        IReadOnlyList<Guid>? customerCategoryIds = null)
    {
        if (string.IsNullOrWhiteSpace(objectKey) || end.HasValue && start.HasValue && end <= start)
        {
            return Result.Failure<Banner>(BannerErrors.InvalidBanner);
        }

        var banner = new Banner(
            Guid.NewGuid(),
            title,
            objectKey,
            targetPath,
            sort,
            start,
            end,
            now);

        Result audienceResult = banner.ReplaceAudience(customerIds, customerCategoryIds);
        return audienceResult.IsFailure
            ? Result.Failure<Banner>(audienceResult.Error)
            : banner;
    }

    public bool IsVisible(DateTime now) =>
        IsActive
        && (!StartsAtUtc.HasValue || StartsAtUtc <= now)
        && (!EndsAtUtc.HasValue || EndsAtUtc >= now);

    public Result Configure(
        string title,
        string objectKey,
        string targetPath,
        int sort,
        DateTime? start,
        DateTime? end,
        bool isActive,
        DateTime now)
    {
        if (string.IsNullOrWhiteSpace(objectKey) || end.HasValue && start.HasValue && end <= start)
        {
            return Result.Failure(BannerErrors.InvalidBanner);
        }

        Title = (title ?? string.Empty).Trim();
        MediaObjectKey = objectKey.Trim();
        TargetPath = (targetPath ?? string.Empty).Trim();
        SortOrder = sort;
        StartsAtUtc = start;
        EndsAtUtc = end;
        IsActive = isActive;
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result Configure(
        string title,
        string objectKey,
        string targetPath,
        int sort,
        DateTime? start,
        DateTime? end,
        bool isActive,
        DateTime now,
        IReadOnlyList<Guid>? customerIds,
        IReadOnlyList<Guid>? customerCategoryIds)
    {
        Result configured = Configure(title, objectKey, targetPath, sort, start, end, isActive, now);
        if (configured.IsFailure)
        {
            return configured;
        }

        return ReplaceAudience(customerIds, customerCategoryIds);
    }

    public void Archive() => IsActive = false;

    public Result ReplaceAudience(
        IReadOnlyList<Guid>? customerIds,
        IReadOnlyList<Guid>? customerCategoryIds)
    {
        if (customerIds?.Any(x => x == Guid.Empty) == true
            || customerCategoryIds?.Any(x => x == Guid.Empty) == true)
        {
            return Result.Failure(BannerErrors.InvalidBanner);
        }

        var customers = (customerIds ?? []).ToHashSet();
        var categories = (customerCategoryIds ?? []).ToHashSet();

        _customers.RemoveAll(x => !customers.Contains(x.CustomerId));
        _customerCategories.RemoveAll(x => !categories.Contains(x.CustomerCategoryId));

        foreach (Guid customerId in customers.Except(_customers.Select(x => x.CustomerId)))
        {
            _customers.Add(BannerCustomer.Create(Id, customerId));
        }

        foreach (Guid categoryId in categories.Except(_customerCategories.Select(x => x.CustomerCategoryId)))
        {
            _customerCategories.Add(BannerCustomerCategory.Create(Id, categoryId));
        }

        return Result.Success();
    }
}
