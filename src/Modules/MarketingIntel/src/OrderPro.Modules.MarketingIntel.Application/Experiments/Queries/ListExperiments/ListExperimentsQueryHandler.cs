using OrderPro.Modules.MarketingIntel.Application.Experiments.Queries;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Experiments.Queries.ListExperiments;

internal sealed class ListExperimentsQueryHandler(IExperimentsQueryRepository queries)
    : IQueryHandler<ListExperimentsQuery, IReadOnlyList<ListedName>>
{
    public async Task<Result<IReadOnlyList<ListedName>>> Handle(ListExperimentsQuery request, CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        IReadOnlyList<ListedName> rows = await queries.ListExperimentsAsync(search, cancellationToken);
        return Result.Success(rows);
    }
}
