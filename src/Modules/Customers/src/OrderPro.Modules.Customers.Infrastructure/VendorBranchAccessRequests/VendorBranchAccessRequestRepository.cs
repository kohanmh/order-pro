using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Domain.VendorBranchAccessRequests;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.Infrastructure.VendorBranchAccessRequests;

internal sealed class VendorBranchAccessRequestRepository(CustomersDbContext context)
    : IVendorBranchAccessRequestRepository
{
    public async Task<Result<Guid>> CreateIfEligibleAsync(
        VendorBranchAccessRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellationToken);

            bool vendorIsMapped = await context.StoreVendorBranches.AnyAsync(
                mapping => mapping.StoreId == request.StoreId && mapping.VendorId == request.VendorId,
                cancellationToken);

            if (vendorIsMapped)
            {
                return Result.Failure<Guid>(VendorBranchAccessRequestErrors.VendorAlreadyActive);
            }

            VendorBranchAccessRequestStatus? existingStatus = await context.VendorBranchAccessRequest
                .Where(existing => existing.StoreId == request.StoreId
                    && existing.VendorId == request.VendorId
                    && existing.Status != VendorBranchAccessRequestStatus.Cancelled)
                .OrderBy(existing => existing.Status)
                .Select(existing => (VendorBranchAccessRequestStatus?)existing.Status)
                .FirstOrDefaultAsync(cancellationToken);

            if (existingStatus is VendorBranchAccessRequestStatus.Pending)
            {
                return Result.Failure<Guid>(VendorBranchAccessRequestErrors.PendingRequestAlreadyExists);
            }

            if (existingStatus is not null)
            {
                return Result.Failure<Guid>(VendorBranchAccessRequestErrors.RequestAlreadyReviewed);
            }

            context.VendorBranchAccessRequest.Add(request);
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return request.Id;
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            context.Entry(request).State = EntityState.Detached;
            return Result.Failure<Guid>(VendorBranchAccessRequestErrors.PendingRequestAlreadyExists);
        }
        catch (Exception exception) when (exception is SqlException { Number: 1205 }
            or DbUpdateException { InnerException: SqlException { Number: 1205 } })
        {
            context.Entry(request).State = EntityState.Detached;
            return Result.Failure<Guid>(VendorBranchAccessRequestErrors.ConcurrencyConflict);
        }
    }

}
