

namespace OrderPro.Modules.Ordering.Domain.DriverLiabilities;

public interface IDriverLiabilityRepository
{
    Task<DriverLiability?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DriverLiability>> ListAsync(
        Guid? driverId,
        DriverLiabilityStatus? status,
        CancellationToken cancellationToken = default);

    void Insert(DriverLiability liability);
}
