using OrderPro.Modules.Ordering.Application.Admin.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Returns;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminDriverLiabilities;

internal sealed class GetAdminDriverLiabilitiesQueryHandler(IAdminQueryRepository repository)
    : IQueryHandler<GetAdminDriverLiabilitiesQuery, IReadOnlyList<DriverLiabilityResponse>>
{
    public async Task<Result<IReadOnlyList<DriverLiabilityResponse>>> Handle(
        GetAdminDriverLiabilitiesQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;
        string[] matchedStatuses = search is null ? [] : OrderingStatusDisplay.DriverLiabilityStatusesMatching(search);
        string[] matchedReasons = search is null ? [] : OrderingStatusDisplay.DriverLiabilityReasonsMatching(search);
        bool hasStatusMatch = matchedStatuses.Length > 0;
        bool hasReasonMatch = matchedReasons.Length > 0;

        IReadOnlyList<Row> rows = await repository.GetAdminDriverLiabilitiesAsync(search, hasStatusMatch, hasReasonMatch, matchedStatuses, matchedReasons, cancellationToken);
        return rows.Select(row => new DriverLiabilityResponse(
            row.Id,
            row.DriverId,
            row.RouteId,
            row.OrderLineId,
            row.ProductId,
            row.Quantity,
            row.UnitPriceMinorUnits,
            row.AmountMinorUnits,
            OrderingStatusDisplay.DriverLiabilityReason(row.Reason),
            OrderingStatusDisplay.DriverLiability(row.Status),
            row.Note,
            RowVersionParser.ToBase64(row.RowVersion),
            false)).ToArray();
    }

    internal sealed record Row(
        Guid Id,
        Guid DriverId,
        Guid RouteId,
        Guid OrderLineId,
        Guid ProductId,
        int Quantity,
        long UnitPriceMinorUnits,
        long AmountMinorUnits,
        string Reason,
        string Status,
        string Note,
        byte[] RowVersion);
}
