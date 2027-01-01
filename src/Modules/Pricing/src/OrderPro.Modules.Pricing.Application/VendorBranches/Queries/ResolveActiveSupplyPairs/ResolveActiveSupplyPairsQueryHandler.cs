
namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.ResolveActiveSupplyPairs;

internal sealed class ResolveActiveSupplyPairsQueryHandler(IActiveSupplyPairsQueryRepository repository)
    : IQueryHandler<ResolveActiveSupplyPairsQuery, IReadOnlyList<ActiveSupplyPairResponse>>
{
    public async Task<Result<IReadOnlyList<ActiveSupplyPairResponse>>> Handle(
        ResolveActiveSupplyPairsQuery request,
        CancellationToken cancellationToken)
    {
        SupplyPairRequest[] pairs =
        [
            .. (request.Pairs ?? [])
                .Where(pair => pair.ProductId != Guid.Empty
                    && pair.VendorBranchId != Guid.Empty
                    && pair.VendorId != Guid.Empty)
                .Distinct()
        ];
        if (pairs.Length == 0)
        {
            return Array.Empty<ActiveSupplyPairResponse>();
        }

        if (pairs.Length > 500)
        {
            return Result.Failure<IReadOnlyList<ActiveSupplyPairResponse>>(PricingErrors.BulkSizeInvalid);
        }

        IReadOnlyList<SupplyRow> rows = await repository.ReadAsync(pairs, cancellationToken);

        var matches = rows
            .GroupBy(row => (row.ProductId, row.VendorBranchId, row.VendorId))
            .ToDictionary(group => group.Key, group => group.ToArray());

        ActiveSupplyPairResponse[] offers =
        [
            .. pairs.Select(pair =>
            {
                if (!matches.TryGetValue((pair.ProductId, pair.VendorBranchId, pair.VendorId), out SupplyRow[]? found)
                    || found.Length == 0)
                {
                    return new ActiveSupplyPairResponse(
                        pair.ProductId, pair.VendorId, pair.VendorBranchId, Guid.Empty, null, "missing");
                }

                if (found.Length > 1)
                {
                    return new ActiveSupplyPairResponse(
                        pair.ProductId, pair.VendorId, pair.VendorBranchId, Guid.Empty, null, "ambiguous");
                }

                SupplyRow row = found[0];
                return new ActiveSupplyPairResponse(
                    pair.ProductId,
                    pair.VendorId,
                    pair.VendorBranchId,
                    row.VendorProductId,
                    row.MinimumQuantity,
                    "active");
            })
        ];

        return offers;
    }

    internal sealed record SupplyRow(
        Guid ProductId,
        Guid VendorBranchId,
        Guid VendorId,
        Guid VendorProductId,
        int? MinimumQuantity);
}

internal interface IActiveSupplyPairsQueryRepository : OrderPro.BuildingBlocks.Application.Data.IQueryRepository
{
    Task<IReadOnlyList<ResolveActiveSupplyPairsQueryHandler.SupplyRow>> ReadAsync(SupplyPairRequest[] pairs, CancellationToken cancellationToken);
}
