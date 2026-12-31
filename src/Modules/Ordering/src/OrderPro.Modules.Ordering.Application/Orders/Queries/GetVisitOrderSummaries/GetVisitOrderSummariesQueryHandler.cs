using OrderPro.Modules.Ordering.Application.Orders.Queries.Persistence;
namespace OrderPro.Modules.Ordering.Application.Orders.Queries.GetVisitOrderSummaries;

internal sealed class GetVisitOrderSummariesQueryHandler(IOrdersQueryRepository repository)
    : IQueryHandler<GetVisitOrderSummariesQuery, IReadOnlyList<VisitOrderSummaryResponse>>
{
    public async Task<Result<IReadOnlyList<VisitOrderSummaryResponse>>> Handle(
        GetVisitOrderSummariesQuery request,
        CancellationToken cancellationToken)
    {
        if (request.VisitId == Guid.Empty)
        {
            return Array.Empty<VisitOrderSummaryResponse>();
        }

        return Result.Success(await repository.GetVisitOrderSummariesAsync(request.VisitId, request.CreatedByUserId, cancellationToken));
    }
}
