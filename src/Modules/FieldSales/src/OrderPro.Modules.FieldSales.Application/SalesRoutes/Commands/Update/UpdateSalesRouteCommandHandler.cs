using System;
using System.Collections.Generic;
using System.Text;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Concurrency;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesLines;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Verification;

namespace OrderPro.Modules.FieldSales.Application.SalesRoutes.Commands.Update;

internal sealed class UpdateSalesRouteCommandHandler(
    ISalesRouteCommandRepository routes,
    ISalesLineCommandRepository salesLines,
    IVisitVerificationPolicyCommandRepository policies,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateSalesRouteCommand, SalesRouteResponse>
{
    public async Task<Result<SalesRouteResponse>> Handle(
        UpdateSalesRouteCommand request,
        CancellationToken cancellationToken)
    {
        Result<byte[]> version = RowVersionParser.Parse(request.RowVersion);
        if (version.IsFailure)
        {
            return Result.Failure<SalesRouteResponse>(version.Error);
        }

        SalesRoute? route = await routes.GetByIdAsync(request.RouteId, cancellationToken);
        if (route is null)
        {
            return Result.Failure<SalesRouteResponse>(SalesRouteErrors.NotFound(request.RouteId));
        }

        if (request.SalesLineId.HasValue && !await salesLines.ExistsAsync(request.SalesLineId.Value, cancellationToken))
        {
            return Result.Failure<SalesRouteResponse>(SalesLineErrors.NotFound(request.SalesLineId.Value));
        }

        if (request.VerificationPolicyId.HasValue
            && !await policies.ExistsAsync(request.VerificationPolicyId.Value, cancellationToken))
        {
            return Result.Failure<SalesRouteResponse>(VerificationErrors.NotFound(request.VerificationPolicyId.Value));
        }

        Result configured = route.Configure(
            request.Name,
            request.Code,
            request.CityId,
            request.SalesLineId,
            request.VerificationPolicyId,
            request.IsActive);
        if (configured.IsFailure)
        {
            return Result.Failure<SalesRouteResponse>(configured.Error);
        }

        if (await routes.IsCodeTakenAsync(route.Code, route.Id, cancellationToken))
        {
            return Result.Failure<SalesRouteResponse>(SalesRouteErrors.CodeAlreadyExists);
        }

        routes.SetOriginalRowVersion(route, version.Value);
        Result save = await unitOfWork.SaveAsync(
            FieldSalesErrors.ConcurrencyConflict,
            SalesRouteErrors.CodeAlreadyExists,
            cancellationToken);

        return save.IsFailure ? Result.Failure<SalesRouteResponse>(save.Error) : SalesRouteMapper.Map(route);
    }
}

