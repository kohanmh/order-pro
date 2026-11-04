using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesLines;

namespace OrderPro.Modules.FieldSales.Domain.Visitors;

public static class VisitorErrors
{
    public static readonly Error InvalidIdentity =
        Error.Problem("Visitors.InvalidIdentity", "Visitor identity is invalid");

    public static readonly Error InvalidText =
        Error.Problem("Visitors.InvalidText", "Required text is invalid");

    public static readonly Error UserAlreadyExists =
        Error.Conflict("Visitors.UserAlreadyExists", "Visitor already exists for this user");

    public static readonly Error CodeAlreadyExists =
        Error.Conflict("Visitors.CodeAlreadyExists", "Visitor code already exists");

    public static Error NotFound(Guid visitorId) =>
        Error.NotFound("Visitors.NotFound", $"The visitor with the identifier {visitorId} was not found");

    public static readonly Error NotActive =
        Error.NotFound("Visitors.NotActive", "Active visitor profile was not found.");

    public static readonly Error InvalidLocation =
        Error.Problem("Visitors.InvalidLocation", "Visitor location payload is invalid.");

    public static readonly Error InvalidLocationHistoryRange =
        Error.Problem(
            "Visitors.InvalidLocationHistoryRange",
            "Location history range must be valid and cannot exceed 31 days.");

    public static readonly Error NotificationUnavailable =
        Error.Problem("Visitors.NotificationUnavailable", "Visitor notification service is unavailable.");
}

public sealed class VisitorProfile : Entity
{
    private VisitorProfile()
    {
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string Code { get; private set; } = null!;
    public Guid? SupervisorId { get; private set; }
    public Guid? SalesLineId { get; private set; }
    public Guid? VendorBranchId { get; private set; }
    public decimal? OutSourceId { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTime CreatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public VisitorProfile? Supervisor { get; private set; }
    public SalesLine? SalesLine { get; private set; }

    public static Result<VisitorProfile> Create(
        Guid userId,
        string code,
        Guid? supervisorId,
        Guid? lineId,
        Guid? branchId,
        DateTime now,
        decimal? outSourceId = null)
    {
        var profile = new VisitorProfile
        {
            Id = Guid.NewGuid(),
            CreatedAtUtc = now
        };

        Result configured = profile.Configure(userId, code, supervisorId, lineId, branchId, true, outSourceId);
        return configured.IsFailure ? Result.Failure<VisitorProfile>(configured.Error) : profile;
    }

    public Result Configure(
        Guid userId,
        string code,
        Guid? supervisorId,
        Guid? lineId,
        Guid? branchId,
        bool isActive,
        decimal? outSourceId = null)
    {
        if (userId == Guid.Empty || supervisorId == Id)
        {
            return Result.Failure(VisitorErrors.InvalidIdentity);
        }

        Result<string> codeText = FieldSalesText.Required(code, 32, VisitorErrors.InvalidText);
        if (codeText.IsFailure)
        {
            return codeText;
        }

        UserId = userId;
        Code = codeText.Value.ToUpperInvariant();
        SupervisorId = supervisorId;
        SalesLineId = lineId;
        VendorBranchId = branchId;
        OutSourceId = outSourceId;
        IsActive = isActive;
        return Result.Success();
    }

    public void Archive() => IsActive = false;
}

public sealed record VisitorRouteGrant(
    Guid CustomerId,
    Guid StoreId,
    bool ScheduleIsActive,
    bool RouteIsActive,
    bool MembershipIsActive,
    bool StoreIsActive);

public sealed record VisitorRouteAccessScope(
    bool IsFieldVisitor,
    bool IsCustomerMember,
    bool CanViewAllFinancials,
    bool CanViewAllOrders,
    bool CanViewWallet,
    IReadOnlySet<Guid> CustomerIds,
    IReadOnlySet<Guid> StoreIds);

public static class VisitorRouteAccessPolicy
{
    public static VisitorRouteAccessScope Resolve(bool visitorProfileIsActive, IEnumerable<VisitorRouteGrant> grants)
    {
        if (!visitorProfileIsActive)
        {
            return new VisitorRouteAccessScope(false, false, false, false, false, new HashSet<Guid>(), new HashSet<Guid>());
        }

        VisitorRouteGrant[] active = grants
            .Where(x => x.ScheduleIsActive && x.RouteIsActive && x.MembershipIsActive
                && x.StoreIsActive && x.CustomerId != Guid.Empty && x.StoreId != Guid.Empty)
            .ToArray();

        return new VisitorRouteAccessScope(
            true,
            false,
            false,
            false,
            false,
            active.Select(x => x.CustomerId).ToHashSet(),
            active.Select(x => x.StoreId).ToHashSet());
    }

    public static bool CanOpenStore(VisitorRouteAccessScope scope, Guid storeId) =>
        scope.IsFieldVisitor && scope.StoreIds.Contains(storeId);

    public static bool CanViewOrder(VisitorRouteAccessScope scope, Guid? storeId) =>
        storeId.HasValue && CanOpenStore(scope, storeId.Value);
}
