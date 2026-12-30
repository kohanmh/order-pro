using OrderPro.Modules.Pricing.Application.VendorBranches.Queries;

using OrderPro.Modules.Pricing.Domain.VendorBranches;
namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetVendorBranchMethodRestrictions;

internal sealed class GetVendorBranchMethodRestrictionsQueryHandler(IVendorBranchQueryRepository repository)
    : IQueryHandler<GetVendorBranchMethodRestrictionsQuery, VendorBranchMethodRestrictionsResponse>
{
    public async Task<Result<VendorBranchMethodRestrictionsResponse>> Handle(
        GetVendorBranchMethodRestrictionsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (request.VendorBranchId == Guid.Empty)
        {
            return Result.Failure<VendorBranchMethodRestrictionsResponse>(
                VendorBranchErrors.NotFound(request.VendorBranchId));
        }

        (BranchRow? branch, IReadOnlyList<RestrictionRow> restrictions) = await repository.GetVendorBranchMethodRestrictionsAsync(request.VendorBranchId, cancellationToken);

        if (branch is null)
        {
            return Result.Failure<VendorBranchMethodRestrictionsResponse>(
                VendorBranchErrors.NotFound(request.VendorBranchId));
        }

        Guid[] payments = Methods(restrictions, nameof(BranchMethodKind.Payment));
        Guid[] deliveries = Methods(restrictions, nameof(BranchMethodKind.Delivery));
        return new VendorBranchMethodRestrictionsResponse(
            request.VendorBranchId,
            payments.Length == 0 ? null : payments,
            deliveries.Length == 0 ? null : deliveries);
    }

    private static Guid[] Methods(IReadOnlyList<RestrictionRow> restrictions, string kind) =>
        [.. restrictions.Where(x => x.Kind == kind).Select(x => x.MethodId).OrderBy(x => x)];

    internal sealed record BranchRow(Guid Id);

    internal sealed record RestrictionRow(string Kind, Guid MethodId);
}
