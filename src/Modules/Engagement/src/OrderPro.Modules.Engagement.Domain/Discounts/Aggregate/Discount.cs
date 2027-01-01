using OrderPro.Modules.Engagement.Domain.Discounts.DiscountCatalogCategories;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountCustomerCategories;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountCustomers;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountProducts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountStoreCategories;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountVendors;
namespace OrderPro.Modules.Engagement.Domain.Discounts;

public sealed class Discount : AggregateRoot<Guid>
{
    private readonly List<DiscountTier> _tiers = [];
    private readonly List<DiscountProduct> _products = [];
    private readonly List<DiscountCatalogCategory> _catalogCategories = [];
    private readonly List<DiscountCustomer> _customers = [];
    private readonly List<DiscountCustomerCategory> _customerCategories = [];
    private readonly List<DiscountStoreCategory> _storeCategories = [];
    private readonly List<DiscountVendor> _vendors = [];

    private Discount()
    {
    }
    private Discount(
        Guid id,
        string name,
        string code,
        DiscountCategory category,
        PromotionValueKind valueKind,
        decimal value,
        decimal minCart,
        decimal maxAmount,
        int minQuantity,
        bool exclusive,
        bool requiresCode,
        int priority,
        int usageLimit,
        DateTime? start,
        DateTime? end,
        DateTime now) : base(id)
    {
        Name = name;
        Code = code;
        Category = category;
        ValueKind = valueKind;
        Value = value;
        MinimumCartAmount = minCart;
        MaximumDiscountAmount = maxAmount;
        MinimumQuantity = minQuantity;
        IsExclusive = exclusive;
        RequiresCode = requiresCode;
        Priority = priority;
        UsageLimit = usageLimit;
        StartsAtUtc = start;
        EndsAtUtc = end;
        CreatedAtUtc = now;
        IsActive = true;
    }
    private Discount(
            Guid id,
            string name,
            string code,
            bool requiresCode,
            DiscountCategory category,
            PromotionValueKind valueKind,
            decimal value,
            decimal minimumCartAmount,
            decimal maximumDiscountAmount,
            Guid? paymentMethodId,
            int minimumQuantity,
            bool isExclusive,
            bool isActive,
            DateTime? startsAtUtc,
            DateTime? endsAtUtc,
            int priority,
            int usageLimit,
            int usageCount,
            int reservedUsageCount,
            int maximumDiscountedQuantity,
            int discountedQuantity,
            int reservedDiscountedQuantity) : base(id)
    {
        Name = name;
        Code = code;
        RequiresCode = requiresCode;
        Category = category;
        ValueKind = valueKind;
        Value = value;
        MinimumCartAmount = minimumCartAmount;
        MaximumDiscountAmount = maximumDiscountAmount;
        PaymentMethodId = paymentMethodId;
        MinimumQuantity = minimumQuantity;
        IsExclusive = isExclusive;
        IsActive = isActive;
        StartsAtUtc = startsAtUtc;
        EndsAtUtc = endsAtUtc;
        Priority = priority;
        UsageLimit = usageLimit;
        UsageCount = usageCount;
        ReservedUsageCount = reservedUsageCount;
        MaximumDiscountedQuantity = maximumDiscountedQuantity;
        DiscountedQuantity = discountedQuantity;
        ReservedDiscountedQuantity = reservedDiscountedQuantity;
    }
    public string Name { get; private set; } = null!;
    public string Code { get; private set; } = null!;
    public bool RequiresCode { get; private set; }
    public DiscountCategory Category { get; private set; }
    public PromotionValueKind ValueKind { get; private set; }
    public decimal Value { get; private set; }
    public decimal MinimumCartAmount { get; private set; }
    public decimal MaximumDiscountAmount { get; private set; }
    public Guid? PaymentMethodId { get; private set; }
    public int MinimumQuantity { get; private set; }
    public bool IsExclusive { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTime? StartsAtUtc { get; private set; }
    public DateTime? EndsAtUtc { get; private set; }
    public int Priority { get; private set; }
    public int UsageLimit { get; private set; }
    public int UsageCount { get; private set; }
    public int ReservedUsageCount { get; private set; }
    public int MaximumDiscountedQuantity { get; private set; }
    public int DiscountedQuantity { get; private set; }
    public int ReservedDiscountedQuantity { get; private set; }
    public decimal? OutsourceId { get; private set; }
    public decimal? OutsourceProductDiscountGroupId { get; private set; }
    public ComboDiscountRules? ComboRules { get; private set; }

    public string? ImagePath { get; private set; }

    public Result ConfigureComboRules(ComboDiscountRules? rules)
    {
        rules ??= ComboRules;
        if (rules is null)
        {
            return Result.Success();
        }

        if (Category != DiscountCategory.Combo
            || !rules.IsValid(Products.Select(item => item.ProductId).ToHashSet())
            || rules.IsGiftChoice && (ValueKind != PromotionValueKind.Percent || Value != 0)
            || !rules.IsGiftChoice && Value <= 0
            || rules.RewardKind == "Percent" && ValueKind != PromotionValueKind.Percent
            || rules.RewardKind == "FixedAmount" && ValueKind != PromotionValueKind.Fixed)
        {
            return Result.Failure(DiscountErrors.InvalidTargeting);
        }

        ComboRules = rules;
        return Result.Success();
    }
    public decimal? OutsourceProductId { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public IReadOnlyCollection<DiscountTier> Tiers => _tiers.AsReadOnly();
    public IReadOnlyCollection<DiscountProduct> Products => _products.AsReadOnly();
    public IReadOnlyCollection<DiscountCatalogCategory> CatalogCategories => _catalogCategories.AsReadOnly();
    public IReadOnlyCollection<DiscountCustomer> Customers => _customers.AsReadOnly();
    public IReadOnlyCollection<DiscountCustomerCategory> CustomerCategories => _customerCategories.AsReadOnly();
    public IReadOnlyCollection<DiscountStoreCategory> StoreCategories => _storeCategories.AsReadOnly();
    public IReadOnlyCollection<DiscountVendor> Vendors => _vendors.AsReadOnly();

    public static Result<Discount> Create(
        string name,
        string code,
        DiscountCategory category,
        PromotionValueKind valueKind,
        decimal value,
        decimal minCart,
        decimal maxAmount,
        int minQuantity,
        bool exclusive,
        bool requiresCode,
        int priority,
        int usageLimit,
        DateTime? start,
        DateTime? end,
        DateTime now)
    {
        if (!SchemeValueAllowed(category, valueKind, value)
            || minCart < 0
            || maxAmount < 0
            || minQuantity < 0
            || usageLimit < 0
            || end.HasValue && start.HasValue && end <= start)
        {
            return Result.Failure<Discount>(DiscountErrors.InvalidScheme);
        }

        Result<string> nameText = EngagementText.Required(name, 200, DiscountErrors.InvalidText);
        if (nameText.IsFailure)
        {
            return Result.Failure<Discount>(nameText.Error);
        }

        Result<string> codeText = EngagementText.Required(code, 50, DiscountErrors.InvalidText);
        if (codeText.IsFailure)
        {
            return Result.Failure<Discount>(codeText.Error);
        }

        return new Discount(
            Guid.NewGuid(),
            nameText.Value,
            codeText.Value.ToUpperInvariant(),
            category,
            valueKind,
            value,
            minCart,
            maxAmount,
            minQuantity,
            exclusive,
            requiresCode,
            priority,
            usageLimit,
            start,
            end,
            now);
    }

    public static Discount Rehydrate(
        Guid id,
        string name,
        string code,
        bool requiresCode,
        DiscountCategory category,
        PromotionValueKind valueKind,
        decimal value,
        decimal minimumCartAmount,
        decimal maximumDiscountAmount,
        Guid? paymentMethodId,
        int minimumQuantity,
        bool isExclusive,
        bool isActive,
        DateTime? startsAtUtc,
        DateTime? endsAtUtc,
        int priority,
        int usageLimit,
        int usageCount,
        int reservedUsageCount,
        int maximumDiscountedQuantity,
        int discountedQuantity,
        int reservedDiscountedQuantity,
        IReadOnlyList<DiscountTier>? tiers = null,
        ComboDiscountRules? comboRules = null,
        string? imagePath = null)
    {
        var discount = new Discount(
            id,
            name,
            code,
            requiresCode,
            category,
            valueKind,
            value,
            minimumCartAmount,
            maximumDiscountAmount,
            paymentMethodId,
            minimumQuantity,
            isExclusive,
            isActive,
            startsAtUtc,
            endsAtUtc,
            priority,
            usageLimit,
            usageCount,
            reservedUsageCount,
            maximumDiscountedQuantity,
            discountedQuantity,
            reservedDiscountedQuantity)
        {
            ComboRules = comboRules,
            ImagePath = NormalizeImagePath(imagePath)
        };
        if (tiers is not null)
        {
            discount._tiers.AddRange(tiers);
        }

        return discount;
    }

    public void SetImagePath(string? imagePath) => ImagePath = NormalizeImagePath(imagePath);

    private static string? NormalizeImagePath(string? imagePath)
    {
        string trimmed = (imagePath ?? string.Empty).Trim();
        return trimmed.Length == 0 ? null : trimmed;
    }

    public void ConfigurePaymentMethod(Guid? paymentMethodId)
    {
        PaymentMethodId = paymentMethodId;
    }

    public Result SetOutsourceKeys(decimal? outsourceId, decimal? productDiscountGroupId, decimal? productId = null)
    {
        if (outsourceId < 0 || productDiscountGroupId < 0 || productId < 0)
        {
            return Result.Failure(DiscountErrors.InvalidScheme);
        }

        OutsourceId = outsourceId;
        OutsourceProductDiscountGroupId = productDiscountGroupId;
        OutsourceProductId = productId;
        return Result.Success();
    }

    public Result ConfigureCapacity(int maximumDiscountedQuantity)
    {
        if (maximumDiscountedQuantity < 0
            || maximumDiscountedQuantity > 0
            && maximumDiscountedQuantity < DiscountedQuantity + ReservedDiscountedQuantity)
        {
            return Result.Failure(DiscountErrors.InvalidQuantityCapacity);
        }

        MaximumDiscountedQuantity = maximumDiscountedQuantity;
        return Result.Success();
    }

    public Result SetActive(bool active)
    {
        if (active)
        {
            Result ready = EnsureVolumeSchemeReady();
            if (ready.IsFailure)
            {
                return ready;
            }
        }

        IsActive = active;
        return Result.Success();
    }

    public Result EnsureVolumeSchemeReady()
    {
        if (Category != DiscountCategory.Volume)
        {
            return Result.Success();
        }

        if (_tiers.Count == 0
            || _tiers.Any(tier => tier.TierOrder <= 0)
            || _tiers.Select(tier => tier.TierOrder).Distinct().Count() != _tiers.Count
            || _tiers.Any(tier => tier.Products.Count == 0)
            || _tiers.Any(tier => DiscountTier.ValidateBounds(
                tier.MinQuantity,
                tier.MaxQuantity,
                tier.MinCartons,
                tier.MaxCartons,
                tier.MinAmount,
                tier.MaxAmount,
                tier.MinDistinctProducts,
                tier.MaxDistinctProducts,
                [.. tier.Products.Select(product => new DiscountTierProductCondition(
                    product.ProductId,
                    product.MinQuantity,
                    product.MaxQuantity,
                    product.IsRequired))]).IsFailure))
        {
            return Result.Failure(DiscountErrors.InvalidTier);
        }

        return Result.Success();
    }

    public Result Configure(
        string name,
        string code,
        DiscountCategory category,
        PromotionValueKind valueKind,
        decimal value,
        decimal minCart,
        decimal maxAmount,
        int minQuantity,
        bool exclusive,
        bool requiresCode,
        int priority,
        int usageLimit,
        DateTime? start,
        DateTime? end,
        bool isActive)
    {
        if (!SchemeValueAllowed(category, valueKind, value)
            || minCart < 0
            || maxAmount < 0
            || minQuantity < 0
            || usageLimit < 0
            || end.HasValue && start.HasValue && end <= start)
        {
            return Result.Failure(DiscountErrors.InvalidScheme);
        }

        Result<string> nameText = EngagementText.Required(name, 200, DiscountErrors.InvalidText);
        if (nameText.IsFailure)
        {
            return Result.Failure(nameText.Error);
        }

        Result<string> codeText = EngagementText.Required(code, 50, DiscountErrors.InvalidText);
        if (codeText.IsFailure)
        {
            return Result.Failure(codeText.Error);
        }

        Name = nameText.Value;
        Code = codeText.Value.ToUpperInvariant();
        Category = category;
        ValueKind = valueKind;
        Value = value;
        MinimumCartAmount = minCart;
        MaximumDiscountAmount = maxAmount;
        MinimumQuantity = minQuantity;
        IsExclusive = exclusive;
        RequiresCode = requiresCode;
        Priority = priority;
        UsageLimit = usageLimit;
        StartsAtUtc = start;
        EndsAtUtc = end;
        IsActive = isActive;
        return Result.Success();
    }

    public Result ReplaceTargets(
        IReadOnlyList<Guid> productIds,
        IReadOnlyList<Guid> catalogCategoryIds,
        IReadOnlyList<Guid> customerIds,
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        IReadOnlyList<Guid> vendorIds)
    {
        Result products = Sync(_products, productIds, id => DiscountProduct.Create(Id, id), x => x.ProductId);
        if (products.IsFailure)
        {
            return products;
        }

        Result categories = Sync(
            _catalogCategories,
            catalogCategoryIds,
            id => DiscountCatalogCategory.Create(Id, id),
            x => x.CategoryId);
        if (categories.IsFailure)
        {
            return categories;
        }

        Result customers = Sync(_customers, customerIds, id => DiscountCustomer.Create(Id, id), x => x.CustomerId);
        if (customers.IsFailure)
        {
            return customers;
        }

        Result customerCategories = Sync(
            _customerCategories,
            customerCategoryIds,
            id => DiscountCustomerCategory.Create(Id, id),
            x => x.CustomerCategoryId);
        if (customerCategories.IsFailure)
        {
            return customerCategories;
        }

        Result storeCategories = Sync(
            _storeCategories,
            storeCategoryIds,
            id => DiscountStoreCategory.Create(Id, id),
            x => x.StoreCategoryId);
        if (storeCategories.IsFailure)
        {
            return storeCategories;
        }

        return Sync(_vendors, vendorIds, id => DiscountVendor.Create(Id, id), x => x.VendorId);
    }

    private static Result Sync<T>(
        List<T> current,
        IReadOnlyList<Guid> ids,
        Func<Guid, Result<T>> create,
        Func<T, Guid> key)
        where T : class
    {
        if (ids.Any(x => x == Guid.Empty))
        {
            return Result.Failure(DiscountErrors.InvalidTargeting);
        }

        Guid[] desired = [.. ids.Distinct()];
        HashSet<Guid> desiredSet = desired.ToHashSet();
        current.RemoveAll(item => !desiredSet.Contains(key(item)));
        var present = current.Select(key).ToHashSet();
        foreach (Guid id in desired)
        {
            if (present.Contains(id))
            {
                continue;
            }

            Result<T> created = create(id);
            if (created.IsFailure)
            {
                return Result.Failure(created.Error);
            }

            current.Add(created.Value);
        }

        return Result.Success();
    }

    public Result ConfigureProductQuantities(IReadOnlyDictionary<Guid, int>? quantities)
    {
        if (quantities is null)
        {
            return Result.Success();
        }

        if (quantities.Any(x => x.Key == Guid.Empty || x.Value < 0)
            || quantities.Keys.Except(_products.Select(x => x.ProductId)).Any())
        {
            return Result.Failure(DiscountErrors.InvalidTargeting);
        }

        foreach (DiscountProduct product in _products)
        {
            Result updated = product.SetQuantity(quantities.GetValueOrDefault(product.ProductId));
            if (updated.IsFailure)
            {
                return updated;
            }
        }

        return Result.Success();
    }

    public bool IsRunning(DateTime now) =>
        IsActive
        && (!StartsAtUtc.HasValue || StartsAtUtc <= now)
        && (!EndsAtUtc.HasValue || EndsAtUtc >= now);

    public bool HasReservableCapacity(int quantity) =>
        (UsageLimit == 0 || UsageCount + ReservedUsageCount < UsageLimit)
        && (MaximumDiscountedQuantity == 0
            || DiscountedQuantity + ReservedDiscountedQuantity + quantity <= MaximumDiscountedQuantity);

    public Result Reserve(int quantity)
    {
        if (quantity < 0 || !HasReservableCapacity(quantity))
        {
            return Result.Failure(DiscountErrors.CapacityExhausted);
        }

        ReservedUsageCount = checked(ReservedUsageCount + 1);
        ReservedDiscountedQuantity = checked(ReservedDiscountedQuantity + quantity);
        return Result.Success();
    }

    public Result CommitReservation(int quantity)
    {
        if (quantity < 0 || ReservedUsageCount <= 0 || ReservedDiscountedQuantity < quantity)
        {
            return Result.Failure(DiscountErrors.ReservationInvalid);
        }

        ReservedUsageCount--;
        ReservedDiscountedQuantity -= quantity;
        UsageCount = checked(UsageCount + 1);
        DiscountedQuantity = checked(DiscountedQuantity + quantity);
        return Result.Success();
    }

    public Result ReleaseReservation(int quantity)
    {
        if (quantity < 0 || ReservedUsageCount <= 0 || ReservedDiscountedQuantity < quantity)
        {
            return Result.Failure(DiscountErrors.ReservationInvalid);
        }

        ReservedUsageCount--;
        ReservedDiscountedQuantity -= quantity;
        return Result.Success();
    }

    public decimal Quote(decimal eligibleAmount)
    {
        if (eligibleAmount < MinimumCartAmount)
        {
            return 0;
        }

        decimal amount = ValueKind == PromotionValueKind.Percent ? eligibleAmount * Value / 100 : Value;
        if (MaximumDiscountAmount > 0)
        {
            amount = Math.Min(amount, MaximumDiscountAmount);
        }

        return decimal.Round(Math.Min(amount, eligibleAmount), 2, MidpointRounding.AwayFromZero);
    }

    public Result ReplaceTiers(IReadOnlyList<DiscountTier> tiers)
    {
        DiscountTier[] incoming = [.. tiers];
        if (incoming.Any(tier => tier.TierOrder <= 0)
            || incoming.Select(tier => tier.TierOrder).Distinct().Count() != incoming.Length)
        {
            return Result.Failure(DiscountErrors.InvalidTier);
        }

        if (Category == DiscountCategory.Volume
            && incoming.Any(tier => tier.Products.Count == 0))
        {
            return Result.Failure(DiscountErrors.InvalidTier);
        }

        incoming = [.. incoming.OrderBy(tier => tier.TierOrder).ThenBy(tier => tier.Id)];
        DiscountTier[] current = [.. _tiers.OrderBy(tier => tier.TierOrder).ThenBy(tier => tier.Id)];
        bool gifts = incoming.Any(tier => tier.GiftOptions.Count > 0)
            || current.Any(tier => tier.GiftOptions.Count > 0);
        if (!gifts
            && current.Length == incoming.Length
            && current.Select(tier => tier.TierOrder).SequenceEqual(incoming.Select(tier => tier.TierOrder)))
        {
            for (int index = 0; index < current.Length; index++)
            {
                DiscountTier next = incoming[index];
                current[index].Apply(
                    next.TierOrder,
                    next.MinQuantity,
                    next.MaxQuantity,
                    next.MinCartons,
                    next.MaxCartons,
                    next.MinAmount,
                    next.MaxAmount,
                    next.MinDistinctProducts,
                    next.MaxDistinctProducts,
                    next.RewardKind,
                    next.Percent,
                    next.FixedAmount,
                    next.RewardScope);
                Result products = current[index].ReplaceProducts(
                    [.. next.Products.Select(product => new DiscountTierProductCondition(
                        product.ProductId,
                        product.MinQuantity,
                        product.MaxQuantity,
                        product.IsRequired))]);
                if (products.IsFailure)
                {
                    return products;
                }
            }

            return Result.Success();
        }

        _tiers.Clear();
        _tiers.AddRange(incoming);
        return Result.Success();
    }

    public IReadOnlySet<Guid> VolumeProductIds() =>
        _tiers.SelectMany(tier => tier.ProductIds).ToHashSet();

    private static bool SchemeValueAllowed(DiscountCategory category, PromotionValueKind valueKind, decimal value) =>
        (category is DiscountCategory.Volume or DiscountCategory.Combo ? value >= 0 : value > 0)
        && (valueKind != PromotionValueKind.Percent || value <= 100);
}
