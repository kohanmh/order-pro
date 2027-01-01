using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Domain.Scores;

public interface ICustomerScoreCommandRepository : IGenericCommandRepository<CustomerScore, Guid>
{
    Task<CustomerScore?> GetScoreAsync(Guid userId, string scoreName, CancellationToken cancellationToken);

    Task<IReadOnlyList<CustomerScore>> ListAllScoresAsync(CancellationToken cancellationToken);
}
