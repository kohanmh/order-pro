using OrderPro.Modules.Ordering.Application.Routing.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Routing.Queries.GetDeliverySlots;

internal sealed class GetDeliverySlotsQueryHandler(
    IRoutingQueryRepository repository,
    IPricingVendorDirectoryApi pricing,
    IDateTimeZoneConverter zones,
    IDateTimeProvider clock)
    : IQueryHandler<GetDeliverySlotsQuery, IReadOnlyList<DeliverySlotResponse>>
{
    public async Task<Result<IReadOnlyList<DeliverySlotResponse>>> Handle(
        GetDeliverySlotsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Result<(DateTime? From, DateTime? To)> window = DeliverySlotDateWindow.Resolve(
            request.Period,
            request.From,
            request.To,
            zones.ToLocal(clock.UtcNow));
        if (window.IsFailure)
        {
            return Result.Failure<IReadOnlyList<DeliverySlotResponse>>(window.Error);
        }

        (DateTime? from, DateTime? to) = window.Value;
        IReadOnlyList<DeliverySlotRow> rows = await repository.GetDeliverySlotsAsync(from, to, cancellationToken);

        Guid[] branchIds = [.. rows.Select(row => row.VendorBranchId).Where(id => id != Guid.Empty).Distinct()];
        Dictionary<Guid, PricingVendorBranchLookup> branches = branchIds.Length == 0
            ? []
            : (await pricing.LookupVendorBranchesAsync(branchIds, cancellationToken))
                .Where(item => item.Id != Guid.Empty)
                .GroupBy(item => item.Id)
                .ToDictionary(group => group.Key, group => group.First());

        (_, _, string searchTerm) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);

        IEnumerable<DeliverySlotRow> filtered = rows;
        if (searchTerm.Length > 0)
        {
            filtered = rows.Where(row =>
                row.Id.ToString().Contains(searchTerm, StringComparison.OrdinalIgnoreCase)
                || branches.TryGetValue(row.VendorBranchId, out PricingVendorBranchLookup? branch)
                && branch.Name.Contains(searchTerm, StringComparison.OrdinalIgnoreCase));
        }

        return filtered.Select(row => RoutingMaps.Slot(
            row,
            branches.TryGetValue(row.VendorBranchId, out PricingVendorBranchLookup? branch) ? branch.Name : string.Empty,
            zones)).ToArray();
    }
}
