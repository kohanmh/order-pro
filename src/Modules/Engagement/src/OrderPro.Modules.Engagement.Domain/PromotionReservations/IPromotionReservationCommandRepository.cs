namespace OrderPro.Modules.Engagement.Domain.PromotionReservations;

public interface IPromotionReservationCommandRepository : IGenericCommandRepository<PromotionReservation, Guid>
{
    Task<PromotionReservation?> GetByKeyAsync(string key, CancellationToken cancellationToken = default);
}
