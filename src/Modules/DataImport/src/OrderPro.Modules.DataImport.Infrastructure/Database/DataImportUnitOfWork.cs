using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.DataImport.Application.Abstractions.Data;

namespace OrderPro.Modules.DataImport.Infrastructure.Database;

internal sealed class DataImportUnitOfWork(DataImportDbContext context) : EfUnitOfWork<DataImportDbContext>(context), IUnitOfWork
{
    private readonly DataImportDbContext _context = context;

    public void ReleaseCommittedTracking()
    {
        if (_context.Database.CurrentTransaction is not null || _context.ChangeTracker.HasChanges())
        {
            throw new InvalidOperationException("Only committed tracking can be released at an extraction page boundary.");
        }
        _context.ChangeTracker.Clear();
    }

    public async Task<Result> SaveAsync(Error concurrencyError, Error conflictError, CancellationToken cancellationToken = default)
    {
        try
        {
            await SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (CommandWriteException exception) when (exception.IsConcurrency)
        {
            return Result.Failure(concurrencyError);
        }
        catch (CommandWriteException)
        {
            return Result.Failure(conflictError);
        }
        catch (DbUpdateException)
        {
            return Result.Failure(conflictError);
        }
    }
}
