using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetAdminVisits;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Verification;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using Visitor = OrderPro.Modules.FieldSales.Domain.Visitors.VisitorProfile;

namespace OrderPro.Modules.FieldSales.Application.Visits.Commands.Override;

internal sealed class OverrideVisitCommandHandler(
    IRouteVisitCommandRepository visits,
    ISalesRouteCommandRepository routes,
    IVisitorProfileCommandRepository visitorProfiles,
    IVisitVerificationPolicyCommandRepository policies,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<OverrideVisitCommand, AdminRouteVisitResponse>
{
    public async Task<Result<AdminRouteVisitResponse>> Handle(
        OverrideVisitCommand request,
        CancellationToken cancellationToken)
    {
        RouteVisit? visit = await visits.GetByIdAsync(request.VisitId, cancellationToken);
        if (visit is null)
        {
            return Result.Failure<AdminRouteVisitResponse>(SalesRouteErrors.VisitNotFound(request.VisitId));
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
            return Result.Failure<AdminRouteVisitResponse>(resolved.Error);
        }

        VisitVerificationPolicy policy = resolved.Value;
        if (!policy.AllowSupervisorOverride)
        {
            return Result.Failure<AdminRouteVisitResponse>(VerificationErrors.OverrideNotAllowed);
        }

        if (!request.HasManagePermission)
        {
            Result actorAllowed = await IsSupervisorOfVisitorAsync(
                visitorProfiles,
                visit.VisitorId,
                request.ActorId,
                cancellationToken);
            if (actorAllowed.IsFailure)
            {
                return Result.Failure<AdminRouteVisitResponse>(actorAllowed.Error);
            }
        }

        Result overridden = visit.OverrideVerification(
            request.ActorId,
            request.Reason,
            clock.UtcNow,
            policy.Id);
        if (overridden.IsFailure)
        {
            return Result.Failure<AdminRouteVisitResponse>(overridden.Error);
        }

        Result save = await unitOfWork.SaveAsync(
            FieldSalesErrors.ConcurrencyConflict,
            FieldSalesErrors.ConcurrencyConflict,
            cancellationToken);

        return save.IsFailure
            ? Result.Failure<AdminRouteVisitResponse>(save.Error)
            : VisitReadModel.MapAdmin(visit);
    }

    private static async Task<Result> IsSupervisorOfVisitorAsync(
        IVisitorProfileCommandRepository visitorProfiles,
        Guid visitorId,
        Guid actorId,
        CancellationToken cancellationToken)
    {
        Visitor? visitor = await visitorProfiles.GetByIdAsync(visitorId, cancellationToken);
        if (visitor?.SupervisorId is not Guid supervisorId)
        {
            return Result.Failure(VerificationErrors.OverrideForbidden);
        }

        if (supervisorId == actorId)
        {
            return Result.Success();
        }

        Visitor? supervisor = await visitorProfiles.GetByIdAsync(supervisorId, cancellationToken);
        return supervisor is not null && supervisor.UserId == actorId
            ? Result.Success()
            : Result.Failure(VerificationErrors.OverrideForbidden);
    }
}
