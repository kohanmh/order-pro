namespace OrderPro.Modules.Engagement.Domain.Discounts;

public interface IDiscountCommandRepository : IGenericCommandRepository<Discount, Guid>
{

    Task<Discount?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Discount>> GetManyForUpdateAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Loads discount headers for reservation, commit, or release without
    /// materializing audience or product collections.
    /// </summary>
    Task<IReadOnlyList<Discount>> GetManyForReservationAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Discount>> GetRunningForUpdateAsync(
        DateTime now,
        CancellationToken cancellationToken = default);

    Task<bool> IsCodeTakenAsync(string code, Guid? excludeId, CancellationToken cancellationToken = default);

    void SetOriginalRowVersion(Discount discount, byte[] rowVersion);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);
}
