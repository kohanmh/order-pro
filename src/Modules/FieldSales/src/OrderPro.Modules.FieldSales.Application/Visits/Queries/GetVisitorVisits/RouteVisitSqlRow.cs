namespace OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitorVisits;

internal sealed class RouteVisitSqlRow
{
    public Guid Id { get; set; }
    public Guid RouteId { get; set; }
    public Guid StoreId { get; set; }
    public Guid CustomerId { get; set; }
    public DateTime VisitDate { get; set; }
    public int Sequence { get; set; }
    public string Status { get; set; } = string.Empty;
    public string Outcome { get; set; } = string.Empty;
    public string OutcomeNote { get; set; } = string.Empty;
    public Guid? AssistedOrderId { get; set; }
    public string? AssistedOrderStatus { get; set; }
    public DateTime? StartedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public string Verification { get; set; } = string.Empty;
    public string VerificationStrength { get; set; } = string.Empty;
    public int? CheckInDistanceMeters { get; set; }
    public bool NfcReady { get; set; }
    public bool QrReady { get; set; }
    public bool GpsReady { get; set; }

    public RouteVisitResponse ToResponse() =>
        new(
            Id,
            RouteId,
            StoreId,
            CustomerId,
            DateOnly.FromDateTime(VisitDate),
            Sequence,
            Status,
            Outcome,
            OutcomeNote,
            AssistedOrderId,
            AssistedOrderStatus,
            StartedAtUtc,
            CompletedAtUtc,
            UpdatedAtUtc,
            Verification,
            VerificationStrength,
            CheckInDistanceMeters,
            NfcReady,
            QrReady,
            GpsReady);
}
