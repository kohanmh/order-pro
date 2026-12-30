using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Customers.Commands.Import;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public Task Import_lock_is_exclusive_across_connections_and_released_on_commit_and_rollback() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            await using AsyncServiceScope owner = provider.CreateAsyncScope();
            await using AsyncServiceScope observer = provider.CreateAsyncScope();
            CustomersDbContext other = observer.ServiceProvider.GetRequiredService<CustomersDbContext>();
            IServiceProvider services = owner.ServiceProvider;
            ICustomersBulkImportSession session = services.GetRequiredService<ICustomersBulkImportSession>();
            ITransactionExecutor<ICustomersUnitOfWork> transactions = services.GetRequiredService<ITransactionExecutor<ICustomersUnitOfWork>>();
            ICustomersUnitOfWork unit = services.GetRequiredService<ICustomersUnitOfWork>();

            Task<int> CanAcquireAsync() => other.Database.SqlQuery<int>(
                $"SELECT APPLOCK_TEST('public', 'OrderPro:import:customers', 'Exclusive', 'Session') AS [Value]")
                .SingleAsync(ct);

            Assert.Equal(1, await CanAcquireAsync());
            using IDisposable chunk = session.BeginChunk();
            await Assert.ThrowsAsync<InvalidOperationException>(() => session.AcquireWriteLockAsync(ct));
            for (int attempt = 0; attempt < 2; attempt++)
            {
                bool rollback = attempt == 0;
                Result result = await transactions.ExecuteAsync(unit, async token =>
                {
                    await session.AcquireWriteLockAsync(token);
                    Assert.Equal(0, await CanAcquireAsync());
                    return rollback ? Result.Failure(CustomerErrors.ConcurrencyConflict) : Result.Success();
                }, TransactionIsolation.Serializable, ct);
                Assert.Equal(rollback, result.IsFailure);
                Assert.Equal(1, await CanAcquireAsync());
            }
        });
}
