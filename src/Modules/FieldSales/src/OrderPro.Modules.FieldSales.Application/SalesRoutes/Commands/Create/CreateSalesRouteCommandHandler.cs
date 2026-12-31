using System;
using System.Collections.Generic;
using System.Text;
using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesLines;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Verification;

namespace OrderPro.Modules.FieldSales.Application.SalesRoutes.Commands.Create;

internal sealed class CreateSalesRouteCommandHandler(
    ISalesRouteCommandRepository routes,
    ISalesLineCommandRepository salesLines,
    IVisitVerificationPolicyCommandRepository policies,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateSalesRouteCommand, FieldSalesResourceResponse>
{
    public async Task<Result<FieldSalesResourceResponse>> Handle(
        CreateSalesRouteCommand request,
        CancellationToken cancellationToken)
    {
        if (request.SalesLineId.HasValue && !await salesLines.ExistsAsync(request.SalesLineId.Value, cancellationToken))
        {
            return Result.Failure<FieldSalesResourceResponse>(SalesLineErrors.NotFound(request.SalesLineId.Value));
        }

        if (request.VerificationPolicyId.HasValue
            && !await policies.ExistsAsync(request.VerificationPolicyId.Value, cancellationToken))
        {
            return Result.Failure<FieldSalesResourceResponse>(
                VerificationErrors.NotFound(request.VerificationPolicyId.Value));
        }

        Result<SalesRoute> create = SalesRoute.Create(request.Name, request.Code, clock.UtcNow);
        if (create.IsFailure)
        {
            return Result.Failure<FieldSalesResourceResponse>(create.Error);
        }

        SalesRoute route = create.Value;
        Result configured = route.Configure(
            request.Name,
            request.Code,
            request.CityId,
            request.SalesLineId,
            request.VerificationPolicyId,
            request.IsActive);
        if (configured.IsFailure)
        {
            return Result.Failure<FieldSalesResourceResponse>(configured.Error);
        }

        if (await routes.IsCodeTakenAsync(route.Code, null, cancellationToken))
        {
            return Result.Failure<FieldSalesResourceResponse>(SalesRouteErrors.CodeAlreadyExists);
        }

        routes.Add(route);
        Result save = await unitOfWork.SaveAsync(
            FieldSalesErrors.ConcurrencyConflict,
            SalesRouteErrors.CodeAlreadyExists,
            cancellationToken);

        return save.IsFailure
            ? Result.Failure<FieldSalesResourceResponse>(save.Error)
            : new FieldSalesResourceResponse(route.Id, false);
    }
}

