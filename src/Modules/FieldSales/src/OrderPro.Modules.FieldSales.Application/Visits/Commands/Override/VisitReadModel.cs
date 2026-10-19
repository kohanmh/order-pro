using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetAdminVisits;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;

namespace OrderPro.Modules.FieldSales.Application.Visits.Commands.Override;

internal static class VisitReadModel
{
    internal static AdminRouteVisitResponse MapAdmin(RouteVisit visit) =>
        new(
            visit.Id,
            visit.RouteId,
            visit.VisitorId,
            visit.StoreId,
            visit.CustomerId,
            visit.VisitDate,
            visit.Sequence,
            visit.Status,
            visit.Outcome,
            visit.OutcomeNote,
            visit.AssistedOrderId,
            visit.ClientOperationId,
            visit.StartedAtUtc,
            visit.CompletedAtUtc,
            visit.Verification,
            visit.VerificationStrength,
            visit.CheckInLatitude,
            visit.CheckInLongitude,
            visit.CheckInDistanceMeters,
            visit.VerificationDetail,
            visit.ScannedNfcTagUid,
            visit.ScannedQrCode,
            visit.CreatedAtUtc,
            visit.UpdatedAtUtc);
}
