using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Finance.Application.Abstractions.Data;

namespace OrderPro.Modules.Finance.Infrastructure.Database;

internal sealed class FinanceUnitOfWork : EfUnitOfWork<FinanceDbContext>, IUnitOfWork
{
    private readonly FinanceDbContext context;
    private readonly EfTransactionExecutor<IUnitOfWork, FinanceDbContext> transactions;

    public FinanceUnitOfWork(FinanceDbContext context) : base(context)
    {
        this.context = context;
        transactions = new(context);
    }

    public async Task<Result> SaveAsync(Error concurrencyError, Error conflictError, CancellationToken cancellationToken = default)
    {
        try
        {
            await SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (CommandWriteException failure)
        {
            context.ChangeTracker.Clear();
            return Result.Failure(failure.IsConcurrency ? concurrencyError : conflictError);
        }
        catch (DbUpdateException)
        {
            context.ChangeTracker.Clear();
            return Result.Failure(conflictError);
        }
    }

    public async Task<Result<T>> ExecuteSerializableAsync<T>(Func<CancellationToken, Task<Result<T>>> action,
        Error concurrencyError, Error conflictError, CancellationToken cancellationToken = default)
    {
        Result<T>? outcome = null;
        Result transaction = await ExecuteSerializableAsync(async token =>
        {
            outcome = await action(token);
            return outcome.IsFailure ? Result.Failure(outcome.Error) : Result.Success();
        }, concurrencyError, conflictError, cancellationToken);
        return transaction.IsFailure ? Result.Failure<T>(transaction.Error) : outcome!;
    }

    public async Task<Result> ExecuteSerializableAsync(Func<CancellationToken, Task<Result>> action,
        Error concurrencyError, Error conflictError, CancellationToken cancellationToken = default)
    {
        try
        {
            return await transactions.ExecuteAsync(this, action, TransactionIsolation.Serializable, cancellationToken);
        }
        catch (CommandWriteException failure)
        {
            return Result.Failure(failure.IsConcurrency ? concurrencyError : conflictError);
        }
        catch (DbUpdateException)
        {
            return Result.Failure(conflictError);
        }
    }
}
