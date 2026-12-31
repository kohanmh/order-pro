using OrderPro.Modules.Ordering.Application.Admin.Queries.Persistence;
using OrderPro.Modules.Ordering.Domain;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Admin;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminAssignments;

internal sealed class GetAdminAssignmentsQueryHandler(IAdminQueryRepository repository)
    : IQueryHandler<GetAdminAssignmentsQuery, IReadOnlyList<AdminAssignmentResponse>>
{
    public async Task<Result<IReadOnlyList<AdminAssignmentResponse>>> Handle(
        GetAdminAssignmentsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;
        string[] matchedStatuses = search is null ? [] : OrderingStatusDisplay.DeliveryStatusesMatching(search);
        IReadOnlyList<AdminAssignmentResponse> rows = await repository.GetAssignmentsAsync(request.DriverId, search, matchedStatuses, cancellationToken);

        return rows
            .Select(row => row with { Status = OrderingStatusDisplay.Delivery(row.Status) })
            .ToArray();
    }
}
