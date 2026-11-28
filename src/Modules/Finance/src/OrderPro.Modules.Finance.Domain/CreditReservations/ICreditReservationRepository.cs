namespace OrderPro.Modules.Finance.Domain.CreditReservations;

public interface ICreditReservationRepository
{
    Task<CreditReservation?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    void Insert(CreditReservation reservation);
}
