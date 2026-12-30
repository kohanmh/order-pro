using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.VendorBranches.Commands.SaveBranchCoverage;
using OrderPro.Modules.Pricing.Domain.VendorBranches;
using OrderPro.Modules.Pricing.Infrastructure.Database;

namespace OrderPro.Modules.Pricing.Infrastructure.VendorBranches;

internal sealed class BranchCoverageWriter(CommandRepositoryContext<PricingDbContext> session, IUnitOfWork unitOfWork, ITransactionExecutor<IUnitOfWork> transactions, IDateTimeProvider clock)
    : GenericCommandRepository<VendorBranch, Guid, PricingDbContext>(session), IBranchCoverageWriter
{
    public async Task<Result> SaveAsync(
        Guid branchId, Guid actor, string vertices, string wkt, bool publish, CancellationToken cancellationToken)
    {
        try
        {
            return await transactions.ExecuteAsync(unitOfWork, async ct =>
            {
                VendorBranch? branch = await SingleRelatedAsync<VendorBranch>(row => row.Id == branchId, ct);
                if (branch is null)
                {
                    return Result.Failure(VendorBranchErrors.NotFound(branchId));
                }

                // Lock the owning vendor row before comparing or changing published coverage.
                _ = await ReadCommandValidationRowsAsync<Guid>(
                    $"SELECT [Id] AS [Value] FROM [pricing].[Vendors] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {branch.VendorId}", ct);

                bool valid = (await ReadCommandValidationRowsAsync<bool>($"""
                    SELECT CAST(CASE WHEN geometry::STGeomFromText({wkt}, 4326).STIsValid() = 1
                      AND geometry::STGeomFromText({wkt}, 4326).STArea() > 0 THEN 1 ELSE 0 END AS bit) AS [Value]
                    """, ct)).Single();

                if (!valid)
                {
                    return Result.Failure(Error.Problem("Coverage.InvalidPolygon", "چندضلعی محدوده معتبر نیست."));
                }

                if (publish)
                {
                    List<string> conflicts = await ReadCommandValidationRowsAsync<string>($"""
                        SELECT [Name] AS [Value]
                        FROM [pricing].[VendorBranches]
                        WHERE [VendorId] = {branch.VendorId} AND [Id] <> {branchId} AND [PublishedCoverageWkt] IS NOT NULL
                          AND geometry::STGeomFromText([PublishedCoverageWkt], 4326)
                            .STIntersection(geometry::STGeomFromText({wkt}, 4326)).STArea() > 0
                        """, ct);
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

                return Result.Success();
            }, TransactionIsolation.ReadCommitted, cancellationToken);
        }
        catch (CommandWriteException exception) when (exception.IsConcurrency)
        {
            return Result.Failure(VendorBranchErrors.ConcurrencyConflict);
        }
        catch (Exception exception) when (PersistenceExceptionClassifier.Classify(exception).ProviderErrorNumber is 6522)
        {
            return Result.Failure(Error.Problem("Coverage.InvalidPolygon", "چندضلعی محدوده معتبر نیست."));
        }
        catch (Exception exception) when (PersistenceExceptionClassifier.Classify(exception).ProviderErrorNumber is 1205 or 1222)
        {
            return Result.Failure(VendorBranchErrors.ConcurrencyConflict);
        }
    }
}
