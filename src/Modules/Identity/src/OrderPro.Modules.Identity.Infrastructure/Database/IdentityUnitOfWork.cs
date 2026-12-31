using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Domain.Users;

namespace OrderPro.Modules.Identity.Infrastructure.Database;

internal sealed class IdentityUnitOfWork(IdentityDbContext context)
    : EfUnitOfWork<IdentityDbContext>(context), IUnitOfWork
{
    private readonly EfTransactionExecutor<IUnitOfWork, IdentityDbContext> transactions = new(context);

    public async Task<Result> ExecuteRegistrationAsync(Func<CancellationToken, Task<Result>> action, CancellationToken cancellationToken)
    {
        try
        {
            return await transactions.ExecuteAsync(this, action, TransactionIsolation.Serializable, cancellationToken);
        }
        catch (CommandWriteException exception) when (exception.InnerException is DbUpdateConcurrencyException
            || exception.InnerException is DbUpdateException { InnerException: SqlException { Number: -2 or 1205 or 1222 or 2601 or 2627 } })
        {
            return Result.Failure(UserErrors.RegistrationPersistenceConflict);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure(UserErrors.RegistrationPersistenceConflict);
        }
        catch (SqlException exception) when (exception.Number is -2 or 1205 or 1222)
        {
            return Result.Failure(UserErrors.RegistrationPersistenceConflict);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: -2 or 1205 or 1222 or 2601 or 2627 })
        {
            return Result.Failure(UserErrors.RegistrationPersistenceConflict);
        }
    }
}
