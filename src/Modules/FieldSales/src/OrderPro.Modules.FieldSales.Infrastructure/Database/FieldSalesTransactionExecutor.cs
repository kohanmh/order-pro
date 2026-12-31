using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;

namespace OrderPro.Modules.FieldSales.Infrastructure.Database;

internal sealed class FieldSalesTransactionExecutor(IUnitOfWork unitOfWork, ITransactionExecutor<IUnitOfWork> transactions) : IFieldSalesTransactionExecutor
{
    public Task<Result<T>> ExecuteSerializableAsync<T>(
        Func<CancellationToken, Task<Result<T>>> action,
        Error concurrencyError,
        Error conflictError,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(action, concurrencyError, conflictError, cancellationToken);

    public async Task<Result> ExecuteSerializableAsync(
        Func<CancellationToken, Task<Result>> action,
        Error concurrencyError,
        Error conflictError,
        CancellationToken cancellationToken = default)
    {
        Result<bool> result = await ExecuteAsync(
            async ct =>
            {
                Result inner = await action(ct);
                return inner.IsFailure ? Result.Failure<bool>(inner.Error) : Result.Success(true);
            },
            concurrencyError,
            conflictError,
            cancellationToken);

        return result.IsFailure ? Result.Failure(result.Error) : Result.Success();
    }

    private async Task<Result<T>> ExecuteAsync<T>(
        Func<CancellationToken, Task<Result<T>>> action,
        Error concurrencyError,
        Error conflictError,
        CancellationToken cancellationToken)
    {
        try
        {
            Result<T>? outcome = null;
            Result result = await transactions.ExecuteAsync(
                unitOfWork,
                async ct =>
                {
                    outcome = await action(ct);
                    return outcome.IsFailure ? Result.Failure(outcome.Error) : Result.Success();
                },
                TransactionIsolation.Serializable,
                cancellationToken);
            return result.IsFailure ? Result.Failure<T>(result.Error) : outcome!;
        }
        catch (CommandWriteException exception) when (exception.IsConcurrency)
        {
            return Result.Failure<T>(concurrencyError);
        }
        catch (CommandWriteException)
        {
            return Result.Failure<T>(conflictError);
        }
        catch (DbUpdateException)
        {
            return Result.Failure<T>(conflictError);
        }
    }

}
