using OrderPro.Modules.FieldSales.Application.SalesLines.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.SalesLineProducts.Moldes;

namespace OrderPro.Modules.FieldSales.Application.SalesLines;

internal sealed class GetSalesLinesQueryHandler(ISalesLineQueryRepository queries)
    : IQueryHandler<GetSalesLinesQuery, PaginatedResult<SalesLineResponse>>
{
    public async Task<Result<PaginatedResult<SalesLineResponse>>> Handle(
        GetSalesLinesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        (int totalCount, List<SalesLineMapper.SalesLineRow> rows) = await queries.GetSalesLinesAsync(page, pageSize, search, cancellationToken);
        return new PaginatedResult<SalesLineResponse>(
            rows.Select(row => SalesLineMapper.Map(row)).ToList(),
            page,
            pageSize,
            totalCount);
    }
}
