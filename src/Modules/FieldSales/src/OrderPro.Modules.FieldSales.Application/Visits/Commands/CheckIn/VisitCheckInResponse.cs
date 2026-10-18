namespace OrderPro.Modules.FieldSales.Application.Visits.Commands.CheckIn;

public sealed record VisitCheckInResponse(
    Guid VisitId,
    bool IsReplay,
    bool Verified,
    string Verification,
    string Strength,
    int? DistanceMeters,
    string VerificationDetail,
    IReadOnlyList<string> Passed,
    IReadOnlyList<string> Failed,
    IReadOnlyList<string> Unavailable,
    IReadOnlyList<string> Reasons);
