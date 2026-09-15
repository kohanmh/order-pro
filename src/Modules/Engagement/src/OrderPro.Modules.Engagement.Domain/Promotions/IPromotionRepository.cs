namespace OrderPro.Modules.Engagement.Domain.Promotions;

public interface IPromotionRepository
{
    Task<Promotion?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Promotion?> GetByCodeAsync(string code, CancellationToken cancellationToken = default);

    void Insert(Promotion promotion);

    void Delete(Promotion promotion);

    Task<bool> IsCodeTakenAsync(string code, Guid? excludeId, CancellationToken cancellationToken = default);

    void SetOriginalRowVersion(Promotion promotion, byte[] rowVersion);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);
}
