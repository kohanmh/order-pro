using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.MarketingIntel.Application.Scores.Queries.GetScores;

public sealed record GetScoresQuery(int Page, int PageSize) : IQuery<PaginatedResult<ListedScoreRow>>;
