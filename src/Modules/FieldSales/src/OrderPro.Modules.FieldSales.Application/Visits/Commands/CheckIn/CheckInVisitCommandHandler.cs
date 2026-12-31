using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Verification;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using Visitor = OrderPro.Modules.FieldSales.Domain.Visitors.VisitorProfile;

namespace OrderPro.Modules.FieldSales.Application.Visits.Commands.CheckIn;

internal sealed class CheckInVisitCommandHandler(
    IVisitorProfileCommandRepository visitorProfiles,
    IRouteVisitCommandRepository visits,
    IRouteStoreCommandRepository stores,
    ISalesRouteCommandRepository routes,
    IVisitVerificationPolicyCommandRepository policies,
    IVisitActivityCommandRepository activities,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<CheckInVisitCommand, VisitCheckInResponse>
{
    public async Task<Result<VisitCheckInResponse>> Handle(
        CheckInVisitCommand request,
        CancellationToken cancellationToken)
    {
        Result<Visitor> visitor = await VisitorLookup.GetActiveAsync(
            visitorProfiles,
            request.SubjectId,
            cancellationToken);
        if (visitor.IsFailure)
        {
            return Result.Failure<VisitCheckInResponse>(visitor.Error);
        }

        RouteVisit? visit = await visits.GetOwnedAsync(visitor.Value.Id, request.VisitId, cancellationToken);
        if (visit is null)
        {
            return Result.Failure<VisitCheckInResponse>(SalesRouteErrors.VisitNotFound(request.VisitId));
        }

        RouteStore? stop = await stores.GetActiveStopAsync(visit.RouteId, visit.StoreId, cancellationToken);
        if (stop is null)
        {
            return Result.Failure<VisitCheckInResponse>(SalesRouteErrors.TrustedStoreMissing);
        }

        SalesRoute? route = await routes.GetByIdAsync(visit.RouteId, cancellationToken);
        VisitVerificationPolicy? routePolicy = route?.VerificationPolicyId is Guid policyId
            ? await policies.GetByIdAsync(policyId, cancellationToken)
            : null;
        VisitVerificationPolicy? defaultPolicy = await policies.GetDefaultAsync(cancellationToken);
        Result<VisitVerificationPolicy> resolved =
            VerificationPolicyResolution.Resolve(routePolicy, defaultPolicy, clock.UtcNow);
        if (resolved.IsFailure)
        {
            return Result.Failure<VisitCheckInResponse>(resolved.Error);
        }

        var evidence = new VisitEvidence(
            CleanLat(request.Latitude),
            CleanLng(request.Longitude),
            request.NfcTagUid,
            request.NfcSignatureValid,
            request.QrCode);
        VisitVerificationResult result = VisitVerificationEngine.Evaluate(resolved.Value, stop, evidence);
        DateTime now = clock.UtcNow;
        Result checkedIn = visit.CheckIn(
            result,
            evidence.Latitude,
            evidence.Longitude,
            now,
            evidence.NfcTagUid,
            evidence.QrCode);
        if (checkedIn.IsFailure)
        {
            return Result.Failure<VisitCheckInResponse>(checkedIn.Error);
        }

        Result<VisitActivity> activity = VisitActivity.Create(
            visit.Id,
            visitor.Value.UserId,
            VisitActivityActions.VisitCheckedIn,
            JsonSerializer.Serialize(new
            {
                verification = result.Status,
                strength = result.Strength,
                distanceMeters = result.DistanceMeters
            }),
            now);
        if (activity.IsFailure)
        {
            return Result.Failure<VisitCheckInResponse>(activity.Error);
        }

        activities.Add(activity.Value);

        Result save = await unitOfWork.SaveAsync(
            FieldSalesErrors.ConcurrencyConflict,
            FieldSalesErrors.ConcurrencyConflict,
            cancellationToken);

        return save.IsFailure
            ? Result.Failure<VisitCheckInResponse>(save.Error)
            : MapCheckIn(visit.Id, result);
    }

    private static VisitCheckInResponse MapCheckIn(Guid visitId, VisitVerificationResult result)
    {
        IReadOnlyList<string> passed = result.Passed;
        IReadOnlyList<string> failed = result.Failed;
        IReadOnlyList<string> unavailable = result.Unavailable;
        IReadOnlyList<string> reasons = result.Reasons;
        if (passed.Count == 0 && failed.Count == 0 && unavailable.Count == 0 && reasons.Count == 0)
        {
            try
            {
                using var doc = JsonDocument.Parse(result.DetailJson);
                passed = ReadStringArray(doc.RootElement, "passed");
                failed = ReadStringArray(doc.RootElement, "failed");
                unavailable = ReadStringArray(doc.RootElement, "unavailable");
                reasons = ReadStringArray(doc.RootElement, "reasons");
            }
            catch (JsonException)
            {
                // Detail parse is best-effort for clients; verification already persisted.
            }
        }

        return new VisitCheckInResponse(
            visitId,
            false,
            result.Verified,
            result.Status,
            result.Strength,
            result.DistanceMeters,
            result.DetailJson,
            passed,
            failed,
            unavailable,
            reasons);
    }

    private static string[] ReadStringArray(JsonElement root, string name) =>
        root.TryGetProperty(name, out JsonElement node) && node.ValueKind == JsonValueKind.Array
            ? node.EnumerateArray().Select(x => x.GetString() ?? string.Empty).Where(x => x.Length > 0).ToArray()
            : [];

    private static decimal? CleanLat(decimal? value) => value is >= -90 and <= 90 ? value : null;

    private static decimal? CleanLng(decimal? value) => value is >= -180 and <= 180 ? value : null;
}
