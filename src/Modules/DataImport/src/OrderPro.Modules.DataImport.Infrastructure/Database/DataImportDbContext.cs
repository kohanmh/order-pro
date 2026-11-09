using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.DataImport.Application.Abstractions.Data;
using OrderPro.Modules.DataImport.Domain.ImportBatches;
using OrderPro.Modules.DataImport.Domain.ImportRecords;
using OrderPro.Modules.DataImport.Domain.SyncCheckpoints;

namespace OrderPro.Modules.DataImport.Infrastructure.Database;

public sealed class DataImportDbContext(DbContextOptions<DataImportDbContext> options) : DbContext(options), IUnitOfWork
{
    internal DbSet<ImportBatch> ImportBatches { get; set; }
    internal DbSet<ImportRecord> ImportRecords { get; set; }
    internal DbSet<SyncCheckpoint> SyncCheckpoints { get; set; }

    public async Task<Result> SaveAsync(Error concurrencyError, Error conflictError, CancellationToken cancellationToken = default)
    {
        try
        {
            await SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure(concurrencyError);
        }
        catch (DbUpdateException)
        {
            return Result.Failure(conflictError);
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.DataImport);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(DataImportDbContext).Assembly);
    }
}
