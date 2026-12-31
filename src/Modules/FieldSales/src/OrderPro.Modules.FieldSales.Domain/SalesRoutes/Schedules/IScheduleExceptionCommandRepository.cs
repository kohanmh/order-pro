using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Domain.SalesRoutes;

public interface IScheduleExceptionCommandRepository : IGenericCommandRepository<ScheduleException, Guid>
{
    Task<IReadOnlyList<ScheduleException>> ListForDayAsync(
        DateOnly day,
        CancellationToken cancellationToken = default);

}
