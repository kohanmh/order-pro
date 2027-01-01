using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.SalesAi.Application.Decisions.Queries.ListDecisions;

internal sealed class ListDecisionsQueryHandler(IListDecisionsQueryRepository repository) : IQueryHandler<ListDecisionsQuery, IReadOnlyList<ListedDecision>>
{
    public async Task<Result<IReadOnlyList<ListedDecision>>> Handle(ListDecisionsQuery request, CancellationToken cancellationToken) =>
        (await repository.ReadAsync(request, cancellationToken)).ToArray();
}
