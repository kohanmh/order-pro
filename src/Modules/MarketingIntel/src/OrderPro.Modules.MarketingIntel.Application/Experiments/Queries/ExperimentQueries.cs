using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Experiments.Queries;

public sealed record ListedName(Guid Id, string Name);
public sealed record ListExperimentsQuery : IQuery<IReadOnlyList<ListedName>>;

internal sealed class ListExperimentsQueryHandler(IMarketingIntelRepository store) : IQueryHandler<ListExperimentsQuery, IReadOnlyList<ListedName>>
{
    public async Task<Result<IReadOnlyList<ListedName>>> Handle(ListExperimentsQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<ExperimentDefinition> rows = await store.ListExperimentsAsync(cancellationToken);
        return rows.Select(item => new ListedName(item.Id, item.Name)).ToArray();
    }
}
