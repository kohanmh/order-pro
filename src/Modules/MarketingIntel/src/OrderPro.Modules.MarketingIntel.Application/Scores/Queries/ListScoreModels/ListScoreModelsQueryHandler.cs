using OrderPro.Modules.MarketingIntel.Application.Scores.Queries;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Scores.Queries.ListScoreModels;

internal sealed class ListScoreModelsQueryHandler(IScoresQueryRepository queries)
    : IQueryHandler<ListScoreModelsQuery, IReadOnlyList<string>>
{
    public async Task<Result<IReadOnlyList<string>>> Handle(
        ListScoreModelsQuery request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<string> names = await queries.ListScoreModelsAsync(cancellationToken);

        return Result.Success(names);
    }
}
