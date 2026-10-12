using OrderPro.Modules.FieldSales.Domain.Planning;

namespace OrderPro.Modules.FieldSales.Application.Abstractions.Planning;

public interface IRoutePlanningReadPort
{
    Task<IReadOnlyList<PlanningRoute>> ListRoutesAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PlanningVisitor>> ListVisitorsAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PlanningSchedule>> ListSchedulesAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PlanningStop>> ListStopsAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PlanningExceptionRule>> ListExceptionsAsync(
        DateOnly day,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ExistingVisitKey>> ListExistingVisitKeysAsync(
        DateOnly day,
        CancellationToken cancellationToken = default);
}
