using Microsoft.Data.SqlClient;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Customers.Infrastructure.Database.Commands;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Bootstrapper;
using OrderPro.Modules.Customers.Infrastructure;
using OrderPro.Modules.Customers.Infrastructure.Database;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed class CheckoutStoreLeaseSqlTests
{
    [Fact]
    public async Task Store_update_waits_for_checkout_and_later_checkout_is_rejected()
    {
        string? database = Environment.GetEnvironmentVariable("ORDERPRO_COVERAGE_QA_SQL");
        Assert.SkipWhen(string.IsNullOrEmpty(database), "Requires a migrated SQL Server test database.");
        CancellationToken ct = TestContext.Current.CancellationToken;
        using var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:ReadDatabase"] = CustomersSqlFixture.ReadConnectionString(new SqlConnectionStringBuilder(database).InitialCatalog),
            ["ConnectionStrings:WriteDatabase"] = database
        };
        await using ServiceProvider services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IConfiguration>(configuration)
            .AddScoped<ISender, Mediator>()
            .AddCustomersModule(configuration)
            .AddKeyedScoped<IDbConnectionFactory>(typeof(CustomersQueryModule), (_, _) => new DbConnectionFactory(database))
            .BuildServiceProvider();
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        Task<Result<int>> WithLease(Guid customerId, Guid storeId, Func<CancellationToken, Task<Result<int>>> action,
            CancellationToken token) =>
            scope.ServiceProvider.GetRequiredService<ICustomerCheckoutApi>().WithActiveStoreAsync(customerId, storeId, action, token);

        DbContextOptions<CustomersDbContext> options = new DbContextOptionsBuilder<CustomersDbContext>()
            .UseSqlServer(database).Options;
        DateTime now = DateTime.UtcNow;
        string code = Guid.NewGuid().ToString("N");
        Customer customer = Customer.Create("Checkout QA", code, "", "", "", "", "", "", "", "", 0, "", "", null, now).Value;
        Store store = Store.Create(Guid.NewGuid(), customer.Id, "Checkout store QA", code, now).Value;

        await using var writer = new CustomersDbContext(options);
        writer.AddRange(customer, store);
        await new CustomersUnitOfWork(writer).SaveChangesAsync(ct);

        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var proceed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            var checkoutFailure = new InvalidOperationException("Checkout failed.");
            Assert.Same(checkoutFailure, await Assert.ThrowsAsync<InvalidOperationException>(() =>
                WithLease(customer.Id, store.Id, _ => throw checkoutFailure, ct)));

            using var interrupted = CancellationTokenSource.CreateLinkedTokenSource(ct);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => WithLease(customer.Id, store.Id, async token =>
            {
                await interrupted.CancelAsync();
                token.ThrowIfCancellationRequested();
                return Result.Success(0);
            }, interrupted.Token));

            Task<Result<int>> checkout = WithLease(customer.Id, store.Id, async token =>
            {
                entered.SetResult();
                await proceed.Task.WaitAsync(token);
                return Result.Success(1);
            }, ct);
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);

            Task<int> deactivate = writer.Set<Store>().Where(row => row.Id == store.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.IsActive, false), ct);
            try
            {
                Task first = await Task.WhenAny(deactivate, Task.Delay(200, ct));
                Assert.NotSame(deactivate, first);
            }
            finally
            {
                proceed.TrySetResult();
            }

            Assert.Equal(1, (await checkout).Value);
            Assert.Equal(1, await deactivate);

            Result<int> after = await WithLease(customer.Id, store.Id,
                _ => throw new InvalidOperationException("The order continuation must not run."), ct);
            Assert.Equal("Stores.Inactive", after.Error.Code);
        }
        finally
        {
            proceed.TrySetResult();
            await DeleteWithDeadlockRetryAsync(
                () => writer.Set<Store>().Where(row => row.Id == store.Id).ExecuteDeleteAsync(ct), ct);
            await DeleteWithDeadlockRetryAsync(
                () => writer.Set<Customer>().Where(row => row.Id == customer.Id).ExecuteDeleteAsync(ct), ct);
        }
    }

    private static async Task DeleteWithDeadlockRetryAsync(Func<Task<int>> delete, CancellationToken cancellationToken)
    {
        for (int attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                await delete();
                return;
            }
            catch (Exception exception) when (attempt < 3 && IsDeadlock(exception))
            {
                await Task.Delay(20 * attempt, cancellationToken);
            }
        }
    }

    private static bool IsDeadlock(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is Microsoft.Data.SqlClient.SqlException { Number: 1205 })
            {
                return true;
            }
        }

        return false;
    }
}
