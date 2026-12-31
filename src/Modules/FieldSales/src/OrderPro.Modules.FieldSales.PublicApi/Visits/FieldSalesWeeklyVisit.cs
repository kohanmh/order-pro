namespace OrderPro.Modules.FieldSales.PublicApi;

public sealed record FieldSalesWeeklyVisit(
    Guid Id,
    Guid RouteId,
    Guid StoreId,
    string StoreName,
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
    bool NfcReady,
    bool QrReady,
    bool GpsReady);
