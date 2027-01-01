using OrderPro.BuildingBlocks.Application.Composition;
using MediatR;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Identity;
using OrderPro.Modules.FieldSales.Application.SalesRoutes;
using OrderPro.Modules.FieldSales.Application.Visits.Commands.Complete;
using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetWeeklyPlans;
using OrderPro.Modules.FieldSales.PublicApi;

namespace OrderPro.Modules.FieldSales.Application.Visits.PublicApi;

[ModulePublicApi(typeof(IFieldSalesVisitApi))]
public sealed class FieldSalesVisitApi(ISender sender, IFieldSalesVisitorCaller caller) : IFieldSalesVisitApi
{
    public async Task<Result<FieldSalesWeeklyPlan>> GetWeeklyPlansAsync(Guid subjectId, CancellationToken cancellationToken)
    {
        Result<string> actor = await caller.AuthorizeAsync(subjectId, cancellationToken);
        if (actor.IsFailure)
        {
            return Result.Failure<FieldSalesWeeklyPlan>(actor.Error);
        }

        Result<WeeklyPlansResponse> result = await sender.Send(new GetWeeklyPlansQuery(subjectId, AccessToken: actor.Value),
            cancellationToken);
        if (result.IsFailure)
        {
            return Result.Failure<FieldSalesWeeklyPlan>(result.Error);
        }

        WeeklyPlansResponse plan = result.Value;
        return new FieldSalesWeeklyPlan(plan.WeekStart, plan.WeekEnd, plan.WeekOffset, plan.Total,
            plan.Done, plan.Remaining, plan.Ordered, plan.Unverified,
            [.. plan.Visits.Select(x => new FieldSalesWeeklyVisit(x.Id, x.RouteId, x.StoreId, x.StoreName,
                x.CustomerId, x.VisitDate, x.Sequence, x.Status, x.Outcome, x.OutcomeNote, x.AssistedOrderId,
                x.AssistedOrderStatus, x.StartedAtUtc, x.CompletedAtUtc, x.UpdatedAtUtc, x.Verification, x.VerificationStrength,
                x.CheckInDistanceMeters, x.NfcReady, x.QrReady, x.GpsReady))]);
    }

    public async Task<Result<FieldSalesVisitCompletion>> CompleteVisitAsync(Guid subjectId, Guid visitId,
        string outcome, string? note, Guid? assistedOrderId, CancellationToken cancellationToken)
    {
        Result<string> actor = await caller.AuthorizeAsync(subjectId, cancellationToken);
        if (actor.IsFailure)
        {
            return Result.Failure<FieldSalesVisitCompletion>(actor.Error);
        }

        Result<FieldSalesResourceResponse> result = await sender.Send(
            new CompleteVisitCommand(subjectId, visitId, outcome, note, assistedOrderId), cancellationToken);
        return result.IsFailure
            ? Result.Failure<FieldSalesVisitCompletion>(result.Error)
            : new FieldSalesVisitCompletion(result.Value.Id, result.Value.IsReplay);
    }
}
