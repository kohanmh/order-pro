using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Verification;

namespace OrderPro.Modules.FieldSales.Application.SalesRoutes.Commands.Assign;

internal sealed class AssignRouteVerificationPolicyCommandHandler(
    ISalesRouteCommandRepository routes,
    IVisitVerificationPolicyCommandRepository policies,
    IUnitOfWork unitOfWork) : ICommandHandler<AssignRouteVerificationPolicyCommand, SalesRouteResponse>
{
    public async Task<Result<SalesRouteResponse>> Handle(
        AssignRouteVerificationPolicyCommand request,
        CancellationToken cancellationToken)
    {
        SalesRoute? route = await routes.GetByIdAsync(request.RouteId, cancellationToken);
        if (route is null)
        {
            return Result.Failure<SalesRouteResponse>(SalesRouteErrors.NotFound(request.RouteId));
        }

        if (request.VerificationPolicyId.HasValue
            && !await policies.ExistsAsync(request.VerificationPolicyId.Value, cancellationToken))
        {
            return Result.Failure<SalesRouteResponse>(VerificationErrors.NotFound(request.VerificationPolicyId.Value));
        }

        Result assigned = route.AssignVerificationPolicy(request.VerificationPolicyId);
        if (assigned.IsFailure)
        {
            return Result.Failure<SalesRouteResponse>(assigned.Error);
        }

        Result save = await unitOfWork.SaveAsync(
            FieldSalesErrors.ConcurrencyConflict,
            FieldSalesErrors.ConcurrencyConflict,
            cancellationToken);

        return save.IsFailure ? Result.Failure<SalesRouteResponse>(save.Error) : SalesRouteMapper.Map(route);
    }
}
