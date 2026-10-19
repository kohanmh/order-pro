namespace OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitorVisits;

public sealed record RouteVisitResponse(
    Guid Id,
    Guid RouteId,
    Guid StoreId,
    Guid CustomerId,
    DateOnly VisitDate,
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
    bool NfcReady = false,
    bool QrReady = false,
    bool GpsReady = false);
