using OrderPro.BuildingBlocks.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Domain.Stores.StoreVendorBranches;
using OrderPro.Modules.Customers.Domain.VendorBranchAccessRequests;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.Infrastructure.VendorBranchAccessRequests.Commands;

internal sealed class VendorBranchAccessRequestCommandRepository(CustomersDbContext context)
    : GenericCommandRepository<VendorBranchAccessRequest, Guid, CustomersDbContext>(context), IVendorBranchAccessRequestCommandRepository
{
    public async Task<Result> StageIfEligibleAsync(
        VendorBranchAccessRequest request,
        CancellationToken cancellationToken)
    {
        if (!HasCurrentTransaction)
        {
            throw new InvalidOperationException("Staging a vendor access request requires the caller's transaction.");
        }

        bool vendorIsMapped = await Set<StoreVendorBranch>().AnyAsync(
            mapping => mapping.StoreId == request.StoreId && mapping.VendorId == request.VendorId,
            cancellationToken);

        if (vendorIsMapped)
        {
            return Result.Failure(VendorBranchAccessRequestErrors.VendorAlreadyActive);
        }

        VendorBranchAccessRequestStatus? existingStatus = await Entities
            .Where(existing => existing.StoreId == request.StoreId
                && existing.VendorId == request.VendorId
                && existing.Status != VendorBranchAccessRequestStatus.Cancelled)
            .OrderBy(existing => existing.Status)
            .Select(existing => (VendorBranchAccessRequestStatus?)existing.Status)
            .FirstOrDefaultAsync(cancellationToken);

        if (existingStatus is VendorBranchAccessRequestStatus.Pending)
        {
            return Result.Failure(VendorBranchAccessRequestErrors.PendingRequestAlreadyExists);
        }

        if (existingStatus is not null)
        {
            return Result.Failure(VendorBranchAccessRequestErrors.RequestAlreadyReviewed);
        }

        Add(request);
        return Result.Success();
    }
}
