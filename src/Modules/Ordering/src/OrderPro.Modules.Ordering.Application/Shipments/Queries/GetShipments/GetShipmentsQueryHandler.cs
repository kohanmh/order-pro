using OrderPro.Modules.Ordering.Application.Shipments.Queries.Persistence;
using OrderPro.Modules.Ordering.Domain.Shipments;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Ordering.Application.Shipments.Queries.GetShipments;

internal sealed class GetShipmentsQueryHandler(IShipmentsQueryRepository repository)
    : IQueryHandler<GetShipmentsQuery, IReadOnlyList<ShipmentResponse>>
{
    public async Task<Result<IReadOnlyList<ShipmentResponse>>> Handle(
        GetShipmentsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string? status = null;
        if (!string.IsNullOrWhiteSpace(request.Status)
            && Enum.TryParse(request.Status, true, out ShipmentStatus parsed))
        {
            status = parsed.ToString();
        }

        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;
        string[] matchedStatuses = search is null ? [] : OrderingStatusDisplay.ShipmentStatusesMatching(search);
        bool hasStatusMatch = matchedStatuses.Length > 0;

        IReadOnlyList<ShipmentRow> rows = await repository.GetShipmentsAsync(request.OrderId, status, search, hasStatusMatch, matchedStatuses, cancellationToken);
        return (await ShipmentReadComposer.LoadAsync(repository, rows, cancellationToken)).ToArray();
    }
}
