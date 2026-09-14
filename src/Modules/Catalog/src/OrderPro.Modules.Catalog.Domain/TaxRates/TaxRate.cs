using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Domain.Categories;
using OrderPro.Modules.Catalog.Domain.Products;

namespace OrderPro.Modules.Catalog.Domain.TaxRates;

public sealed class TaxRate : Entity
{
    private readonly List<Category> _categories = [];
    private readonly List<Product> _products = [];

    private TaxRate()
    {
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;
    public decimal Percent { get; private set; }
    public bool IsDefault { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public IReadOnlyCollection<Category> Categories => _categories.AsReadOnly();
    public IReadOnlyCollection<Product> Products => _products.AsReadOnly();

    public static Result<TaxRate> Create(
        string name,
        decimal percent,
        bool isDefault,
        DateTime now)
    {
        var taxRate = new TaxRate
        {
            Id = Guid.NewGuid(),
            Name = name.Trim(),
            IsDefault = isDefault,
            IsActive = true,
            CreatedAtUtc = now
        };

        Result percentResult = taxRate.SetPercent(percent);
        return percentResult.IsFailure
            ? Result.Failure<TaxRate>(percentResult.Error)
            : taxRate;
    }

    public Result Update(string name, decimal percent, bool isDefault, bool isActive)
    {
        Result percentResult = SetPercent(percent);
        if (percentResult.IsFailure)
        {
            return percentResult;
        }

        Name = name.Trim();
        Configure(isDefault, isActive);
        return Result.Success();
    }

    public Result SetPercent(decimal percent)
    {
        if (percent is < 0 or > 100)
        {
            return Result.Failure(TaxRateErrors.InvalidPercent);
        }

        Percent = decimal.Round(percent, 2, MidpointRounding.ToEven);
        return Result.Success();
    }

    public void Configure(bool isDefault, bool isActive)
    {
        IsDefault = isDefault;
        IsActive = isActive;
    }

    public void Archive()
    {
        IsActive = false;
        IsDefault = false;
    }
}
