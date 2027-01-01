using OrderPro.Modules.MarketingIntel.Application.Models.Queries;
using OrderPro.Modules.MarketingIntel.Application.Models.ReadModels;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Models.Queries.GetModels;

internal sealed class GetModelsQueryHandler(IModelsQueryRepository queries)
    : IQueryHandler<GetModelsQuery, PaginatedResult<ModelItemResponse>>
{
    public async Task<Result<PaginatedResult<ModelItemResponse>>> Handle(
        GetModelsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        (int totalCount, IReadOnlyList<GetModelsRow> rows) = await queries.GetModelsAsync(search, page, pageSize, cancellationToken);

        List<ModelItemResponse> items =
        [
            .. rows.Select(row => new ModelItemResponse(
                row.Id,
                row.Name,
                row.Version,
                row.Status,
                row.CreatedAtUtc))
        ];

        return new PaginatedResult<ModelItemResponse>(items, page, pageSize, totalCount);
    }
}
