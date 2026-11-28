namespace OrderPro.Modules.Engagement.Domain.PromotionReservations;

public interface IPromotionReservationRepository
{
    Task<PromotionReservation?> GetByKeyAsync(string key, CancellationToken cancellationToken = default);

    Task<PromotionReservation?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    void Insert(PromotionReservation reservation);
}
