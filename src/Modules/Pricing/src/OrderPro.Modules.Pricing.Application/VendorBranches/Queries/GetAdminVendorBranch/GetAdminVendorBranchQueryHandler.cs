using OrderPro.Modules.Pricing.Application.VendorBranches.Queries;
using OrderPro.Modules.Ordering.PublicApi;
using OrderPro.Modules.Pricing.Domain.VendorBranches;

namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetAdminVendorBranch;

internal sealed class GetAdminVendorBranchQueryHandler(
    IVendorBranchQueryRepository repository,
    IOrderingMethodsApi orderingApi)
    : IQueryHandler<GetAdminVendorBranchQuery, VendorBranchAdminResponse>
{
    public async Task<Result<VendorBranchAdminResponse>> Handle(
        GetAdminVendorBranchQuery request,
        CancellationToken cancellationToken)
    {
        (BranchRow? vendorBranch, IReadOnlyList<RestrictionRow> restrictions) = await repository.GetAdminVendorBranchAsync(request.Id, cancellationToken);
        if (vendorBranch is null)
        {
            return Result.Failure<VendorBranchAdminResponse>(VendorBranchErrors.NotFound(request.Id));
        }

        Guid[] paymentIds =
        [
            .. restrictions
                .Where(x => x.Kind == nameof(BranchMethodKind.Payment))
                .Select(x => x.MethodId)
        ];
        Guid[] deliveryIds =
        [
            .. restrictions
                .Where(x => x.Kind == nameof(BranchMethodKind.Delivery))
                .Select(x => x.MethodId)
        ];

        Task<IReadOnlyDictionary<Guid, string>> paymentNamesTask =
            orderingApi.GetPaymentMethodNamesAsync(paymentIds, cancellationToken);
        Task<IReadOnlyDictionary<Guid, string>> deliveryNamesTask =
            orderingApi.GetDeliveryMethodNamesAsync(deliveryIds, cancellationToken);
        await Task.WhenAll(paymentNamesTask, deliveryNamesTask);

        return VendorBranchAdminMapping.ToResponse(
            vendorBranch,
            restrictions,
            await paymentNamesTask,
            await deliveryNamesTask);
    }
}
