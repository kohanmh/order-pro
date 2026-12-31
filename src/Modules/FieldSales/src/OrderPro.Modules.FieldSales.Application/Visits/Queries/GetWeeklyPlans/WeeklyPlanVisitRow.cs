namespace OrderPro.Modules.FieldSales.Application.Visits.Queries.GetWeeklyPlans;

internal sealed record WeeklyPlanVisitRow(
    Guid Id,
    Guid RouteId,
    Guid StoreId,
    Guid CustomerId,
    DateTime VisitDate,
    int Sequence,
    string Status,
    string Outcome,
    string OutcomeNote,
    Guid? AssistedOrderId,
    string? AssistedOrderStatus,
    DateTime? StartedAtUtc,
    DateTime? CompletedAtUtc,
    DateTime UpdatedAtUtc,
    string Verification,
    string VerificationStrength,
    int? CheckInDistanceMeters,
    bool NfcReady,
    bool QrReady,
    bool GpsReady);
