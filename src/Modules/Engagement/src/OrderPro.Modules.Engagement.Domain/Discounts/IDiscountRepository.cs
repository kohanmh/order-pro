namespace OrderPro.Modules.Engagement.Domain.Discounts;

public interface IDiscountRepository
{
    Task<Discount?> GetAsync(Guid id, CancellationToken cancellationToken = default);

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

    void Insert(Discount discount);

    void Delete(Discount discount);

    Task<bool> IsCodeTakenAsync(string code, Guid? excludeId, CancellationToken cancellationToken = default);

    void SetOriginalRowVersion(Discount discount, byte[] rowVersion);

    Task<int> UpdateEditableFieldsAsync(Discount discount, CancellationToken cancellationToken = default);

    void TrackCollectionChangesOnly(Discount discount);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);
}
