using OrderPro.Modules.Ordering.Application.Admin;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.Persistence;

internal partial interface IAdminQueryRepository : IQueryRepository
{
    Task<IReadOnlyList<AdminAssignmentResponse>> GetAssignmentsAsync(Guid? driverId, string? search, string[] matchedStatuses, CancellationToken cancellationToken);
}
