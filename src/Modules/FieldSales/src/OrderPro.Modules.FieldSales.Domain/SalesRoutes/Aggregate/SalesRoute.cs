using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesLines;
using OrderPro.Modules.FieldSales.Domain.Verification;

namespace OrderPro.Modules.FieldSales.Domain.SalesRoutes;

public sealed class SalesRoute : AggregateRoot<Guid>
{
    private readonly List<RouteStore> _stores = [];
    private readonly List<RouteSchedule> _schedules = [];
    private readonly List<RouteVisit> _visits = [];

    private SalesRoute()
    {
    }

    private SalesRoute(Guid id, string name, string code, DateTime createdAtUtc)
        : base(id)
    {
        Name = name;
        Code = code;
        CreatedAtUtc = createdAtUtc;
    }

    public string Name { get; private set; } = null!;
    public string Code { get; private set; } = null!;
    public bool IsActive { get; private set; } = true;
    public int? CityId { get; private set; }
    public Guid? SalesLineId { get; private set; }
    public Guid? VerificationPolicyId { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public SalesLine? SalesLine { get; private set; }
    public VisitVerificationPolicy? VerificationPolicy { get; private set; }
    public IReadOnlyCollection<RouteStore> Stores => _stores.AsReadOnly();
    public IReadOnlyCollection<RouteSchedule> Schedules => _schedules.AsReadOnly();
    public IReadOnlyCollection<RouteVisit> Visits => _visits.AsReadOnly();

    public static Result<SalesRoute> Create(string name, string code, DateTime now)
    {
        Result<string> nameText = FieldSalesText.Required(name, 120, SalesRouteErrors.InvalidText);
        if (nameText.IsFailure)
        {
            return Result.Failure<SalesRoute>(nameText.Error);
        }

        Result<string> codeText = FieldSalesText.Required(code, 32, SalesRouteErrors.InvalidText);
        if (codeText.IsFailure)
        {
            return Result.Failure<SalesRoute>(codeText.Error);
        }

        return new SalesRoute(Guid.NewGuid(), nameText.Value, codeText.Value.ToUpperInvariant(), now);
    }

    public Result AssignVerificationPolicy(Guid? policyId)
    {
        if (policyId == Guid.Empty)
        {
            return Result.Failure(SalesRouteErrors.InvalidPolicy);
        }

        VerificationPolicyId = policyId;
        return Result.Success();
    }

    public Result Configure(string name, string code, int? cityId, Guid? salesLineId, Guid? policyId, bool isActive)
    {
        Result<string> nameText = FieldSalesText.Required(name, 120, SalesRouteErrors.InvalidText);
        if (nameText.IsFailure)
        {
            return nameText;
        }

        Result<string> codeText = FieldSalesText.Required(code, 32, SalesRouteErrors.InvalidText);
        if (codeText.IsFailure)
        {
            return codeText;
        }

        Result policy = AssignVerificationPolicy(policyId);
        if (policy.IsFailure)
        {
            return policy;
        }

        Name = nameText.Value;
        Code = codeText.Value.ToUpperInvariant();
        CityId = cityId;
        SalesLineId = salesLineId;
        IsActive = isActive;
        return Result.Success();
    }

    public void Archive() => IsActive = false;
}
