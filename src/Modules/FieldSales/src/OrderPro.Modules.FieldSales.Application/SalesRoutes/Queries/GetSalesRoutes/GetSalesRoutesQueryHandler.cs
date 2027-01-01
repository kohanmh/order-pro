using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.GetSalesRoutes;

internal sealed class GetSalesRoutesQueryHandler(ISalesRouteQueryRepository queries)
    : IQueryHandler<GetSalesRoutesQuery, PaginatedResult<SalesRouteListItemResponse>>
{
    public async Task<Result<PaginatedResult<SalesRouteListItemResponse>>> Handle(
        GetSalesRoutesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        (int totalCount, List<SalesRouteListRow> rows) = await queries.GetSalesRoutesAsync(page, pageSize, term, request.SalesLineId, request.VerificationPolicyId, request.IsActive, cancellationToken);

        List<SalesRouteListItemResponse> items = [.. rows.Select(Map)];
        return new PaginatedResult<SalesRouteListItemResponse>(items, page, pageSize, totalCount);
    }

    private static SalesRouteListItemResponse Map(SalesRouteListRow row) =>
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
