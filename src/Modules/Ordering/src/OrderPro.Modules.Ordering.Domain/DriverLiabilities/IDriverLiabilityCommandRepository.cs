namespace OrderPro.Modules.Ordering.Domain.DriverLiabilities;

public interface IDriverLiabilityCommandRepository : IGenericCommandRepository<DriverLiability, Guid>
{
    Task<IReadOnlyList<DriverLiability>> ListAsync(
        Guid? driverId,
        DriverLiabilityStatus? status,
        CancellationToken cancellationToken = default);

}
