using OrderPro.Modules.Inventory.Application.Maintenance.Queries;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Inventory.Application.Maintenance.Queries.GetInventoryDiscrepancies;

internal sealed class GetInventoryDiscrepanciesQueryHandler(
    IMaintenanceQueryRepository repository,
    IDateTimeProvider clock)
    : IQueryHandler<GetInventoryDiscrepanciesQuery, IReadOnlyList<InventoryDiscrepancyResponse>>
{
    public async Task<Result<IReadOnlyList<InventoryDiscrepancyResponse>>> Handle(
        GetInventoryDiscrepanciesQuery request,
        CancellationToken cancellationToken)
    {

        var today = DateOnly.FromDateTime(clock.UtcNow);

        List<InventoryDiscrepancyResponse> rows =
            await repository.GetInventoryDiscrepanciesAsync(today, cancellationToken);

        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        if (term.Length == 0)
        {
            return rows;
        }

        return rows
            .Where(item =>
                (item.StockId?.ToString().Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                || item.ProductId.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
                || item.WarehouseId.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
                || (item.Reason?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false))
            .ToList();
    }
}
