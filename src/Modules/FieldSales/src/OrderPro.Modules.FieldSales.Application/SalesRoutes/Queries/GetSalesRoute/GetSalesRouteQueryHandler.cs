using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.GetSalesRoutes;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;

namespace OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.GetSalesRoute;

internal sealed class GetSalesRouteQueryHandler(ISalesRouteQueryRepository queries)
    : IQueryHandler<GetSalesRouteQuery, SalesRouteListItemResponse>
{
    public async Task<Result<SalesRouteListItemResponse>> Handle(
        GetSalesRouteQuery request,
        CancellationToken cancellationToken)
    {
        SalesRouteDetailRow? row = await queries.GetSalesRouteAsync(request, cancellationToken);

        return row is null
            ? Result.Failure<SalesRouteListItemResponse>(SalesRouteErrors.NotFound(request.Id))
            : Map(row);
    }

    private static SalesRouteListItemResponse Map(SalesRouteDetailRow row) =>
        new(
            row.Id,
            row.Name,
            row.Code,
            row.IsActive,
            row.CityId,
            row.SalesLineId is Guid salesLineId
                ? new SalesRouteNamedRef(salesLineId, row.SalesLineName ?? string.Empty)
                : null,
            row.VerificationPolicyId is Guid policyId
                ? new SalesRouteNamedRef(policyId, row.VerificationPolicyName ?? string.Empty)
                : null,
            row.CreatedAtUtc,
            Convert.ToBase64String(row.RowVersion ?? []));


}
