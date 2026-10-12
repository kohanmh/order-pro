using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Domain.Verification;

namespace OrderPro.Modules.FieldSales.Domain.SalesRoutes;

public sealed class RouteVisit : Entity
{
    private static readonly string[] AllowedOutcomes = ["ordered", "no_order", "closed", "owner_absent", "refused"];

    private RouteVisit()
    {
    }

    public Guid Id { get; private set; }
    public Guid RouteId { get; private set; }
    public Guid VisitorId { get; private set; }
    public Guid StoreId { get; private set; }
    public Guid CustomerId { get; private set; }
    public DateTime VisitDate { get; private set; }
    public int Sequence { get; private set; }
    public string Status { get; private set; } = "planned";
    public string Outcome { get; private set; } = string.Empty;
    public string OutcomeNote { get; private set; } = string.Empty;
    public Guid? AssistedOrderId { get; private set; }
    public string ClientOperationId { get; private set; } = null!;
    public DateTime? StartedAtUtc { get; private set; }
    public DateTime? CompletedAtUtc { get; private set; }
    public string Verification { get; private set; } = string.Empty;
    public string VerificationStrength { get; private set; } = string.Empty;
    public decimal? CheckInLatitude { get; private set; }
    public decimal? CheckInLongitude { get; private set; }
    public int? CheckInDistanceMeters { get; private set; }
    public string VerificationDetail { get; private set; } = "{}";
    public string ScannedNfcTagUid { get; private set; } = string.Empty;
    public string ScannedQrCode { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    public SalesRoute Route { get; private set; } = null!;

    public static Result<RouteVisit> Plan(
        Guid routeId,
        Guid visitorId,
        Guid storeId,
        Guid customerId,
        DateTime date,
        int sequence,
        string clientKey,
        DateTime now)
    {
        if (new[] { routeId, visitorId, storeId, customerId }.Any(x => x == Guid.Empty))
        {
            return Result.Failure<RouteVisit>(SalesRouteErrors.IdentifiersRequired);
        }

        Result<string> key = FieldSalesText.Required(clientKey, 160, SalesRouteErrors.InvalidText);
        if (key.IsFailure)
        {
            return Result.Failure<RouteVisit>(key.Error);
        }

        return new RouteVisit
        {
            Id = Guid.NewGuid(),
            RouteId = routeId,
            VisitorId = visitorId,
            StoreId = storeId,
            CustomerId = customerId,
            VisitDate = date,
            Sequence = sequence,
            ClientOperationId = key.Value,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
    }

    public Result Start(DateTime now)
    {
        if (Status is "done" or "skipped")
        {
            return Result.Failure(SalesRouteErrors.ClosedVisit);
        }

        StartedAtUtc ??= now;
        Status = "in_progress";
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result CheckIn(
        VisitVerificationResult result,
        decimal? latitude,
        decimal? longitude,
        DateTime now,
        string? scannedNfcTagUid = null,
        string? scannedQrCode = null)
    {
        if (Status is "done" or "skipped")
        {
            return Result.Failure(SalesRouteErrors.ClosedVisit);
        }

        Verification = result.Status;
        VerificationStrength = result.Strength;
        CheckInLatitude = latitude;
        CheckInLongitude = longitude;
        CheckInDistanceMeters = result.DistanceMeters;
        VerificationDetail = result.DetailJson;
        ScannedNfcTagUid = (scannedNfcTagUid ?? string.Empty).Trim();
        ScannedQrCode = (scannedQrCode ?? string.Empty).Trim();
        StartedAtUtc ??= now;
        Status = "in_progress";
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public void CloseStale(DateTime now)
    {
        if (Status != "planned")
        {
            return;
        }

        Status = "skipped";
        Outcome = "no_order";
        OutcomeNote = "Automatically closed because the planned visit was never opened.";
        CompletedAtUtc = now;
        UpdatedAtUtc = now;
    }

    public Result OverrideVerification(Guid supervisorId, string reason, DateTime now, Guid? policyId = null)
    {
        if (supervisorId == Guid.Empty)
        {
            return Result.Failure(SalesRouteErrors.SupervisorRequired);
        }

        if (Verification != "unverified")
        {
            return Result.Failure(SalesRouteErrors.OnlyUnverifiedCanOverride);
        }

        string trimmed = (reason ?? string.Empty).Trim();
        if (trimmed.Length is 0 or > 300)
        {
            return Result.Failure(SalesRouteErrors.InvalidOverrideReason);
        }

        VerificationDetail = JsonSerializer.Serialize(new
        {
            originalEvidence = VerificationDetail,
            overrideBy = supervisorId,
            overrideReason = trimmed,
            overriddenAtUtc = now,
            policyId
        });
        Verification = "overridden";
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result Complete(string outcome, string? note, Guid? assistedOrderId, DateTime now)
    {
        if (Status == "done")
        {
            return Result.Failure(SalesRouteErrors.AlreadyCompleted);
        }

        if (!AllowedOutcomes.Contains(outcome))
        {
            return Result.Failure(SalesRouteErrors.InvalidOutcome);
        }

        if (outcome == "ordered" && (assistedOrderId is null || assistedOrderId == Guid.Empty))
        {
            return Result.Failure(SalesRouteErrors.OrderRequired);
        }

        if (StartedAtUtc is null)
        {
            StartedAtUtc = now;
            if (string.IsNullOrEmpty(Verification))
            {
                Verification = "unverified";
            }
        }

        string trimmedNote = (note ?? string.Empty).Trim();
        Outcome = outcome;
        OutcomeNote = trimmedNote[..Math.Min(trimmedNote.Length, 300)];
        AssistedOrderId = assistedOrderId is null || assistedOrderId == Guid.Empty ? null : assistedOrderId;
        Status = "done";
        CompletedAtUtc = now;
        UpdatedAtUtc = now;
        return Result.Success();
    }
}

public sealed class AssistedOrder : Entity
{
    private AssistedOrder()
    {
    }

    public Guid Id { get; private set; }
    public Guid VisitId { get; private set; }
    public Guid CustomerId { get; private set; }
    public Guid StoreId { get; private set; }
    public Guid VisitorId { get; private set; }
    public string ClientOperationId { get; private set; } = null!;
    public string Status { get; private set; } = "submitted";
    public DateTime CreatedAtUtc { get; private set; }

    public RouteVisit Visit { get; private set; } = null!;

    public static Result<AssistedOrder> Submit(
        Guid visitId,
        Guid customerId,
        Guid storeId,
        Guid visitorId,
        string key,
        DateTime now)
    {
        Result<string> clientKey = FieldSalesText.Required(key, 160, SalesRouteErrors.InvalidText);
        if (clientKey.IsFailure)
        {
            return Result.Failure<AssistedOrder>(clientKey.Error);
        }

        return new AssistedOrder
        {
            Id = Guid.NewGuid(),
            VisitId = visitId,
            CustomerId = customerId,
            StoreId = storeId,
            VisitorId = visitorId,
            ClientOperationId = clientKey.Value,
            CreatedAtUtc = now
        };
    }
}
