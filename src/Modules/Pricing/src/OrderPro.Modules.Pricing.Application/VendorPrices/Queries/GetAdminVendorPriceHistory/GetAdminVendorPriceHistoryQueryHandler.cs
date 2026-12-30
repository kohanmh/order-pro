using OrderPro.Modules.Pricing.Application.VendorPrices.Queries;
using OrderPro.Modules.Pricing.Domain.VendorPrices;

namespace OrderPro.Modules.Pricing.Application.VendorPrices.Queries.GetAdminVendorPriceHistory;

internal sealed class GetAdminVendorPriceHistoryQueryHandler(IVendorPriceQueryRepository repository)
    : IQueryHandler<GetAdminVendorPriceHistoryQuery, IReadOnlyList<VendorPriceHistoryResponse>>
{
    public async Task<Result<IReadOnlyList<VendorPriceHistoryResponse>>> Handle(
        GetAdminVendorPriceHistoryQuery request,
        CancellationToken cancellationToken)
    {
        bool exists = await repository.VendorPriceExistsAsync(request.VendorPriceId, cancellationToken);

        if (!exists)
        {
            return Result.Failure<IReadOnlyList<VendorPriceHistoryResponse>>(
                VendorPriceErrors.NotFound(request.VendorPriceId));
        }

        return Result.Success<IReadOnlyList<VendorPriceHistoryResponse>>(await repository.GetAdminVendorPriceHistoryAsync(request.VendorPriceId, cancellationToken));
    }
}
