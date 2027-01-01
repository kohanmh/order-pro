using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Audit.Queries;

internal sealed class ListAuditQueryHandler(IAuditQueryRepository queries)
    : IQueryHandler<ListAuditQuery, IReadOnlyList<ListedAudit>>
{
    public async Task<Result<IReadOnlyList<ListedAudit>>> Handle(ListAuditQuery request, CancellationToken cancellationToken)
    {
        int take = request.Take < 1 ? 50 : Math.Min(request.Take, 200);
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        IReadOnlyList<ListedAudit> rows = await queries.ListAuditAsync(search, take, cancellationToken);
        return Result.Success(rows);
    }
}
