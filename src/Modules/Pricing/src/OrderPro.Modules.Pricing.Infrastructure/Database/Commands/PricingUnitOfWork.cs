using OrderPro.BuildingBlocks.Application.Data;
using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;

namespace OrderPro.Modules.Pricing.Infrastructure.Database.Commands;

internal sealed class PricingUnitOfWork(PricingDbContext context) : EfUnitOfWork<PricingDbContext>(context), IUnitOfWork
{
    private readonly EfTransactionExecutor<IUnitOfWork, PricingDbContext> transactions = new(context);

    public async Task<Result> SaveAsync(Error concurrencyError, Error conflictError, CancellationToken cancellationToken = default)
    {
        try
        {
            await SaveChangesAsync(cancellationToken);
            return Result.Success();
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

    public async Task<Result> ExecuteInTransactionAsync(Func<CancellationToken, Task<Result>> stage,
        Error concurrencyError, Error conflictError, CancellationToken cancellationToken)
    {
        try
        {
            return await transactions.ExecuteAsync(this, stage, TransactionIsolation.ReadCommitted, cancellationToken);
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
}