using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;

namespace OrderPro.Modules.Catalog.Infrastructure.Database.Commands;

internal sealed class CatalogUnitOfWork : EfUnitOfWork<CatalogDbContext>, IUnitOfWork
{
    private readonly CatalogDbContext _context;

    private readonly EfTransactionExecutor<IUnitOfWork, CatalogDbContext> _transactions;

    public CatalogUnitOfWork(CatalogDbContext context) : base(context)
    {
        _context = context;
        _transactions = new EfTransactionExecutor<IUnitOfWork, CatalogDbContext>(context);
    }

    public Task<Result> SaveAsync(
        Error concurrencyError,
        Error conflictError,
        CancellationToken cancellationToken = default) =>
        MapWriteErrorsAsync(async () =>
        {
            await SaveChangesAsync(cancellationToken);
            return Result.Success();
        }, concurrencyError, conflictError);

    public Task<Result> SaveInTransactionAsync(
        Action stageChanges,
        Error concurrencyError,
        Error conflictError,
        CancellationToken cancellationToken) =>
        MapWriteErrorsAsync(() => _transactions.ExecuteAsync(
            this,
            token =>
            {
                token.ThrowIfCancellationRequested();
                stageChanges();
                return Task.FromResult(Result.Success());
            },
            TransactionIsolation.ReadCommitted,
            cancellationToken), concurrencyError, conflictError);

    private static async Task<Result> MapWriteErrorsAsync(
        Func<Task<Result>> persist,
        Error concurrencyError,
        Error conflictError)
    {
        try
        {
            return await persist();
        }
        catch (CommandWriteException exception)
        {
            return Result.Failure(exception.IsConcurrency ? concurrencyError : conflictError);
        }
        catch (DbUpdateException)
        {
            return Result.Failure(conflictError);
        }
    }

    public void ClearChanges() => _context.ChangeTracker.Clear();
}
