using MediatR;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.SalesLineScope.Queries.Get;
using OrderPro.Modules.FieldSales.Application.Visitors;

namespace OrderPro.Modules.FieldSales.Application.SalesLineScope.Queries.Scope;

internal sealed class ValidateSalesLineScopeQueryHandler(ISender sender)
    : IQueryHandler<ValidateSalesLineScopeQuery, ValidateSalesLineScopeResponse>
{
    public async Task<Result<ValidateSalesLineScopeResponse>> Handle(
        ValidateSalesLineScopeQuery request,
        CancellationToken cancellationToken)
    {
        Result<SalesLineScopeResponse> scope =
            await sender.Send(new GetSalesLineScopeQuery(request.SubjectId), cancellationToken);
        if (scope.IsFailure)
        {
            return Result.Failure<ValidateSalesLineScopeResponse>(scope.Error);
        }

        Guid[] candidates = (request.ProductIds ?? [])
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToArray();

        if (!scope.Value.Restricted)
        {
            return new ValidateSalesLineScopeResponse(false, scope.Value.SalesLineId, candidates, []);
        }

        var allowedSet = scope.Value.ProductIds.ToHashSet();
        Guid[] allowed = candidates.Where(allowedSet.Contains).ToArray();
        Guid[] denied = candidates.Where(id => !allowedSet.Contains(id)).ToArray();
        return new ValidateSalesLineScopeResponse(true, scope.Value.SalesLineId, allowed, denied);
    }
}
