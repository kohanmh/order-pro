using System.Data.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.Customers.Application.Customers.Commands.CreateCustomer;
using OrderPro.Modules.Customers.Application.Customers.Commands.ImportCustomers;
using OrderPro.Modules.Customers.Application.Geography.Cities.Commands.Create;
using OrderPro.Modules.Customers.Application.Geography.Countries.Commands.Create;
using OrderPro.Modules.Customers.Application.Geography.Provinces.Commands.Create;
using OrderPro.Modules.Customers.Application.Stores.Commands.ImportStores;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCategoryMemberships;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMemberships;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Customer_create_commit_failure_rolls_back_customer_membership_and_idempotency_rows(bool cancel)
    {
        var interruption = new CustomerCommitInterruption();
        return WithDatabaseAsync(async (provider, ct) =>
        {
            var command = new CreateCustomerCommand(Guid.NewGuid(), "ATOMIC", "Atomic customer", "atomic-create", "", "");
            Assert.Equal(CustomerErrors.InvalidCategories,
                (await SendCommandAsync(provider, command with { CategoryIds = [Guid.NewGuid()] }, ct)).Error);
            await VerifyEmptyCustomerMutationAsync(provider, ct);

            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(ct);
            interruption.Armed = true;
            if (cancel)
            {
                interruption.CancelOnCommit = cancellation;
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => SendCommandAsync(provider, command, cancellation.Token));
            }
            else
            {
                InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() => SendCommandAsync(provider, command, ct));
                Assert.Equal(CustomerCommitInterruption.Message, error.Message);
            }

            // The interceptor observed these rows inside the actual transaction, after EF issued its writes.
            Assert.Equal((1, 1, 1), interruption.PendingRows);
            await VerifyEmptyCustomerMutationAsync(provider, ct);

            Guid customer = (await SendCommandAsync(provider, command, ct)).Value;
            Assert.Equal(customer, (await SendCommandAsync(provider, command, ct)).Value);
            Assert.Equal(CustomerErrors.IdempotencyConflict,
                (await SendCommandAsync(provider, command with { ActorUserId = Guid.NewGuid() }, ct)).Error);
            Assert.Equal(CustomerErrors.CodeAlreadyExists(command.Code!),
                (await SendCommandAsync(provider, command with { IdempotencyKey = "same-code" }, ct)).Error);
            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.Equal(customer, (await db.Set<Customer>().SingleAsync(ct)).Id);
                CustomerMembership membership = await db.Set<CustomerMembership>().SingleAsync(ct);
                Assert.Equal((customer, command.ActorUserId), (membership.CustomerId, membership.UserId));
                Assert.Equal(customer, (await db.Set<IdempotencyRecord>().SingleAsync(ct)).ResourceId);
                Assert.Empty(await db.Set<CustomerCategoryMembership>().ToListAsync(ct));
                Assert.Empty(await db.Set<OutboxMessage>().ToListAsync(ct));
            });
        }, services => services.AddDbContext<CustomersDbContext>(options => options.AddInterceptors(interruption)));
    }

    private static Task VerifyEmptyCustomerMutationAsync(ServiceProvider provider, CancellationToken ct) =>
        VerifyCommandStateAsync(provider, async db =>
        {
            Assert.False(await db.Set<Customer>().AnyAsync(ct));
            Assert.False(await db.Set<CustomerMembership>().AnyAsync(ct));
            Assert.False(await db.Set<OutboxMessage>().AnyAsync(ct));
            Assert.False(await db.Set<IdempotencyRecord>().AnyAsync(ct));
        });

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public Task Import_commit_interruption_rolls_back_the_chunk_and_releases_changes_for_retry(bool customers, bool cancel)
    {
        var interruption = new CustomerCommitInterruption(importCustomers: customers);
        return WithDatabaseAsync(async (provider, ct) =>
        {
            (Guid customer, Guid store, _) = await SeedCustomerAndStoresAsync(provider, ct);
            int? city = null;
            if (!customers)
            {
                int country = (await SendCommandAsync(provider, new CreateCountryCommand("Fixture country", "FIX"), ct)).Value;
                int province = (await SendCommandAsync(provider, new CreateProvinceCommand(country, "Fixture province", "FIX"), ct)).Value;
                city = (await SendCommandAsync(provider, new CreateCityCommand(province, "Fixture city"), ct)).Value;
            }

            var inserted = Guid.NewGuid();
            var update = new ImportCustomerItem(customer, ImportCustomerActions.Update, "change", customer.ToString("N"), "Updated");
            var storeUpdate = new ImportStoreItem(store, ImportStoreActions.Update, "change", customer, "Updated", "TEST", CityId: city);
            object command = customers
                ? new ImportCustomersCommand([
                    update,
                    new(inserted, ImportCustomerActions.Upsert, "new", "ADDED", "Added"),
                    update with { Name = "Rejected", IdempotencyKey = "duplicate" }])
                : new ImportStoresCommand([
                    storeUpdate,
                    new(inserted, ImportStoreActions.Upsert, "new", customer, "Added", "ADDED", CityId: city),
                    storeUpdate with { Name = "Rejected", IdempotencyKey = "duplicate" }]);

            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            IServiceProvider services = scope.ServiceProvider;
            ISender sender = services.GetRequiredService<ISender>();
            CustomersDbContext context = services.GetRequiredService<CustomersDbContext>();
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(ct);
            interruption.Armed = true;
            if (cancel)
            {
                interruption.CancelOnCommit = cancellation;
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => sender.Send(command, cancellation.Token));
            }
            else
            {
                InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() => sender.Send(command, ct));
                Assert.Equal(CustomerCommitInterruption.Message, error.Message);
            }

            Assert.Equal((1, 1, 0), interruption.PendingRows);
            Assert.Empty(context.ChangeTracker.Entries());
            await VerifyImportStateAsync(committed: false);
            Result retried = Assert.IsAssignableFrom<Result>(await sender.Send(command, ct));
            Assert.True(retried.IsSuccess, retried.Error.Code);
            Assert.Empty(context.ChangeTracker.Entries());
            await VerifyImportStateAsync(committed: true);

            Task VerifyImportStateAsync(bool committed) => VerifyCommandStateAsync(provider, async db =>
            {
                Assert.Equal(committed && customers ? "Updated" : "Test customer",
                    (await db.Set<Customer>().SingleAsync(row => row.Id == customer, ct)).Name);
                Store persisted = await db.Set<Store>().SingleAsync(row => row.Id == store, ct);
                Assert.Equal(committed && !customers ? "Updated" : "Command test store", persisted.Name);
                Assert.Equal(committed && !customers ? city : null, persisted.CityId);
                Assert.Equal(committed && customers, await db.Set<Customer>().AnyAsync(row => row.Id == inserted, ct));
                Assert.Equal(committed && !customers, await db.Set<Store>().AnyAsync(row => row.Id == inserted, ct));
                if (committed && !customers)
                {
                    Assert.Equal(city, (await db.Set<Store>().SingleAsync(row => row.Id == inserted, ct)).CityId);
                }
                Assert.Empty(await db.Set<OutboxMessage>().ToListAsync(ct));
                List<IdempotencyRecord> receipts = await db.Set<IdempotencyRecord>().ToListAsync(ct);
                Assert.Equal(committed ? 2 : 0, receipts.Count);
                Assert.All(receipts, row => Assert.Equal((2, true), (row.ResultVersion, row.CompletedAtUtc.HasValue)));
            });
        }, services => services.AddDbContext<CustomersDbContext>(options => options.AddInterceptors(interruption)));
    }

    private sealed class CustomerCommitInterruption(bool? importCustomers = null) : DbTransactionInterceptor
    {
        public const string Message = "Fixture interruption before SQL commit.";
        public bool Armed { get; set; }
        public CancellationTokenSource? CancelOnCommit { get; set; }
        public (int First, int Second, int Third) PendingRows { get; private set; }

        public override async ValueTask<InterceptionResult> TransactionCommittingAsync(
            DbTransaction transaction, TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
        {
            if (!Armed)
            {
                return result;
            }

            Armed = false;
            await using DbCommand command = transaction.Connection!.CreateCommand();
            command.Transaction = transaction;
#pragma warning disable CA2100 // Choose between fixed fixture queries without interpolating identifiers or data.
            command.CommandText = importCustomers switch
            {
                true => """
                    SELECT (SELECT COUNT(*) FROM customers.Customers WHERE Name=N'Updated'),
                           (SELECT COUNT(*) FROM customers.Customers WHERE Code=N'ADDED'),
                           (SELECT COUNT(*) FROM customers.Customers WHERE Name=N'Rejected');
                    """,
                false => """
                    SELECT (SELECT COUNT(*) FROM customers.Stores WHERE Name=N'Updated' AND CityId IS NOT NULL),
                           (SELECT COUNT(*) FROM customers.Stores WHERE Code=N'ADDED' AND CityId IS NOT NULL),
                           (SELECT COUNT(*) FROM customers.Stores WHERE Name=N'Rejected');
                    """,
                null => """
                    SELECT (SELECT COUNT(*) FROM customers.Customers),
                           (SELECT COUNT(*) FROM customers.CustomerMemberships),
                           (SELECT COUNT(*) FROM customers.IdempotencyRecords);
                    """
            };
#pragma warning restore CA2100
            await using (DbDataReader reader = await command.ExecuteReaderAsync(cancellationToken))
            {
                Assert.True(await reader.ReadAsync(cancellationToken));
                PendingRows = (reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2));
            }

            if (CancelOnCommit is not null)
            {
                await CancelOnCommit.CancelAsync();
                cancellationToken.ThrowIfCancellationRequested();
            }

            throw new InvalidOperationException(Message);
        }
    }
}
