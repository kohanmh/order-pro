namespace OrderPro.Modules.Engagement.Domain.Promotions;

public interface IPromotionCommandRepository : IGenericCommandRepository<Promotion, Guid>
{

    Task<Promotion?> GetByCodeAsync(string code, CancellationToken cancellationToken = default);

    Task<bool> IsCodeTakenAsync(string code, Guid? excludeId, CancellationToken cancellationToken = default);

    void SetOriginalRowVersion(Promotion promotion, byte[] rowVersion);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);
}
