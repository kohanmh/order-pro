namespace OrderPro.Modules.Finance.Domain.Credits;

public interface ICreditReservationRepository
{
    Task<CreditReservation?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    void Insert(CreditReservation reservation);
}
