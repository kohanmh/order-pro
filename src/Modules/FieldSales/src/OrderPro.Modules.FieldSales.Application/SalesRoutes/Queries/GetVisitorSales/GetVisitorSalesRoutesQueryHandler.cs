using OrderPro.Modules.FieldSales.Application.Visitors.Queries.Persistence;
using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Domain.Visitors;

namespace OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.GetVisitorSales;

internal sealed class GetVisitorSalesRoutesQueryHandler(
    IVisitorQueryRepository visitorProfiles,
    ISalesRouteQueryRepository queries)
    : IQueryHandler<GetVisitorSalesRoutesQuery, IReadOnlyList<VisitorSalesRouteResponse>>
{
    public async Task<Result<IReadOnlyList<VisitorSalesRouteResponse>>> Handle(
        GetVisitorSalesRoutesQuery request,
        CancellationToken cancellationToken)
    {
        Result<VisitorScopeRow> visitor = await VisitorLookup.GetActiveAsync(
            visitorProfiles,
            request.SubjectId,
            cancellationToken);
        if (visitor.IsFailure)
        {
            return Result.Failure<IReadOnlyList<VisitorSalesRouteResponse>>(visitor.Error);
        }

        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;
        List<VisitorSalesRouteResponse> rows = await queries.GetVisitorSalesRoutesAsync(visitor.Value.Id, search, cancellationToken);
        return rows;
    }
}
