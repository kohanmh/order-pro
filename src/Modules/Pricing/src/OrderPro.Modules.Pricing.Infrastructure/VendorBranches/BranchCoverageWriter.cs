using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.VendorBranches.Commands.SaveBranchCoverage;
using OrderPro.Modules.Pricing.Domain.VendorBranches;
using OrderPro.Modules.Pricing.Infrastructure.Database;

namespace OrderPro.Modules.Pricing.Infrastructure.VendorBranches;

internal sealed class BranchCoverageWriter(PricingDbContext context, IDateTimeProvider clock) : IBranchCoverageWriter
{
    public async Task<Result> SaveAsync(
        Guid branchId, Guid actor, string vertices, string wkt, bool publish, CancellationToken cancellationToken)
    {
        await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            VendorBranch? branch = await context.VendorBranches.SingleOrDefaultAsync(
                row => row.Id == branchId, cancellationToken);
            if (branch is null)
            {
                return Result.Failure(VendorBranchErrors.NotFound(branchId));
            }

            // Lock the owning vendor row before comparing or changing published coverage.
            _ = await context.Database.SqlQuery<Guid>(
                $"SELECT [Id] AS [Value] FROM [pricing].[Vendors] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {branch.VendorId}")
                .ToListAsync(cancellationToken);

            bool valid = await context.Database.SqlQuery<bool>($"""
                SELECT CAST(CASE WHEN geometry::STGeomFromText({wkt}, 4326).STIsValid() = 1
                  AND geometry::STGeomFromText({wkt}, 4326).STArea() > 0 THEN 1 ELSE 0 END AS bit) AS [Value]
                """).SingleAsync(cancellationToken);

            if (!valid)
            {
                return Result.Failure(Error.Problem("Coverage.InvalidPolygon", "چندضلعی محدوده معتبر نیست."));
            }

            if (publish)
            {
                List<string> conflicts = await context.Database.SqlQuery<string>($"""
                    SELECT [Name] AS [Value]
                    FROM [pricing].[VendorBranches]
                    WHERE [VendorId] = {branch.VendorId} AND [Id] <> {branchId} AND [PublishedCoverageWkt] IS NOT NULL
                      AND geometry::STGeomFromText([PublishedCoverageWkt], 4326)
                        .STIntersection(geometry::STGeomFromText({wkt}, 4326)).STArea() > 0
                    """).ToListAsync(cancellationToken);
                if (conflicts.Count > 0)
                {
                    return Result.Failure(Error.Conflict(
                        "Coverage.Overlap", $"محدوده با این شعب تداخل دارد: {string.Join("، ", conflicts)}"));
                }

                branch.PublishCoverage(vertices, wkt, actor, clock.UtcNow);
            }
            else
            {
                branch.SaveCoverageDraft(vertices);
            }

            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure(VendorBranchErrors.ConcurrencyConflict);
        }
        catch (Microsoft.Data.SqlClient.SqlException exception) when (exception.Number is 6522)
        {
            return Result.Failure(Error.Problem("Coverage.InvalidPolygon", "چندضلعی محدوده معتبر نیست."));
        }
        catch (Microsoft.Data.SqlClient.SqlException exception) when (exception.Number is 1205 or 1222)
        {
            return Result.Failure(VendorBranchErrors.ConcurrencyConflict);
        }
    }
}
