using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Domain.SalesLines;

public sealed class SalesLine : AggregateRoot<Guid>
{
    private readonly List<SalesLineProduct> _products = [];

    private SalesLine()
    {
    }

    private SalesLine(Guid id, DateTime createdAtUtc)
        : base(id)
    {
        CreatedAtUtc = createdAtUtc;
    }

    public string Name { get; private set; } = null!;
    public string Code { get; private set; } = null!;
    public Guid? VendorBranchId { get; private set; }
    public decimal? OutSourceId { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public IReadOnlyCollection<SalesLineProduct> Products => _products.AsReadOnly();

    public static Result<SalesLine> Create(
        string name,
        string code,
        Guid? branchId,
        DateTime now,
        decimal? outSourceId = null)
    {
        var line = new SalesLine(Guid.NewGuid(), now);

        Result configured = line.Configure(name, code, branchId, true, now, outSourceId);
        return configured.IsFailure ? Result.Failure<SalesLine>(configured.Error) : line;
    }

    public Result Configure(
        string name,
        string code,
        Guid? branchId,
        bool isActive,
        DateTime now,
        decimal? outSourceId = null)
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
        OutSourceId = outSourceId;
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
