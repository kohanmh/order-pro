using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Domain.SalesLines;

public static class SalesLineErrors
{
    public static readonly Error InvalidText =
        Error.Problem("SalesLines.InvalidText", "Required text is invalid");

    public static readonly Error CodeAlreadyExists =
        Error.Conflict("SalesLines.CodeAlreadyExists", "Sales line code already exists");

    public static Error NotFound(Guid salesLineId) =>
        Error.NotFound("SalesLines.NotFound", $"The sales line with the identifier {salesLineId} was not found");
}

public sealed class SalesLine : Entity
{
    private readonly List<SalesLineProduct> _products = [];

    private SalesLine()
    {
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;
    public string Code { get; private set; } = null!;
    public Guid? VendorBranchId { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public IReadOnlyCollection<SalesLineProduct> Products => _products.AsReadOnly();

    public static Result<SalesLine> Create(string name, string code, Guid? branchId, DateTime now)
    {
        var line = new SalesLine
        {
            Id = Guid.NewGuid(),
            CreatedAtUtc = now
        };

        Result configured = line.Configure(name, code, branchId, true, now);
        return configured.IsFailure ? Result.Failure<SalesLine>(configured.Error) : line;
    }

    public Result Configure(string name, string code, Guid? branchId, bool isActive, DateTime now)
    {
        Result<string> nameText = FieldSalesText.Required(name, 120, SalesLineErrors.InvalidText);
        if (nameText.IsFailure)
        {
            return nameText;
        }

        Result<string> codeText = FieldSalesText.Required(code, 32, SalesLineErrors.InvalidText);
        if (codeText.IsFailure)
        {
            return codeText;
        }

        Name = nameText.Value;
        Code = codeText.Value.ToUpperInvariant();
        VendorBranchId = branchId;
        IsActive = isActive;
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public void Archive(DateTime now)
    {
        IsActive = false;
        UpdatedAtUtc = now;
    }
}

public sealed class SalesLineProduct : Entity
{
    private SalesLineProduct()
    {
    }

    public Guid Id { get; private set; }
    public Guid SalesLineId { get; private set; }
    public Guid ProductId { get; private set; }

    public SalesLine SalesLine { get; private set; } = null!;

    public static SalesLineProduct Create(Guid salesLineId, Guid productId) =>
        new()
        {
            Id = Guid.NewGuid(),
            SalesLineId = salesLineId,
            ProductId = productId
        };
}

public static class SalesLineAccessPolicy
{
    public static Guid? ResolveLineId(
        bool isAuthenticated,
        bool visitorIsActive,
        Guid? salesLineId,
        bool salesLineIsActive) =>
        isAuthenticated && visitorIsActive && salesLineId.HasValue && salesLineIsActive ? salesLineId : null;

    public static IReadOnlySet<Guid>? Resolve(
        bool isAuthenticated,
        bool hasActiveVisitor,
        bool hasActiveLine,
        IEnumerable<Guid> lineProducts,
        IReadOnlySet<Guid>? categoryProducts = null)
    {
        if (!isAuthenticated || !hasActiveVisitor || !hasActiveLine)
        {
            return categoryProducts;
        }

        var line = lineProducts.ToHashSet();
        if (line.Count == 0)
        {
            return categoryProducts;
        }

        return categoryProducts is null ? line : line.Intersect(categoryProducts).ToHashSet();
    }

    public static bool CanOrder(Guid? productId, IReadOnlySet<Guid>? allowedProducts) =>
        allowedProducts is null || productId.HasValue && allowedProducts.Contains(productId.Value);

    public static IReadOnlyList<T> Filter<T>(
        IEnumerable<T> products,
        Func<T, Guid> productId,
        IReadOnlySet<Guid>? allowedProducts) =>
        allowedProducts is null
            ? products.ToArray()
            : products.Where(x => allowedProducts.Contains(productId(x))).DistinctBy(productId).ToArray();

    public static IReadOnlySet<Guid> MembershipSet(Guid? resolvedLineId, IEnumerable<Guid> lineProducts) =>
        resolvedLineId.HasValue ? lineProducts.ToHashSet() : new HashSet<Guid>();
}
