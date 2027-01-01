using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.MarketingIntel.Domain.Scores;
using OrderPro.Modules.MarketingIntel.Infrastructure.Database;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Scores.Commands;

internal sealed class CustomerScoreCommandRepository(CommandRepositoryContext<MarketingIntelDbContext> context)
    : GenericCommandRepository<CustomerScore, Guid, MarketingIntelDbContext>(context), ICustomerScoreCommandRepository
{
    public Task<CustomerScore?> GetScoreAsync(Guid userId, string scoreName, CancellationToken cancellationToken) =>
        FirstRelatedAsync<CustomerScore>(item => item.UserId == userId && item.ScoreName == scoreName, cancellationToken);

    public async Task<IReadOnlyList<CustomerScore>> ListAllScoresAsync(CancellationToken cancellationToken) =>
        await LoadAsync(_ => true, cancellationToken);
}
