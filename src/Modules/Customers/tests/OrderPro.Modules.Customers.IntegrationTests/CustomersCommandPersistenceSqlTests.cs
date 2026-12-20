using System.Data.Common;
using System.Reflection;
using MassTransit;
using MediatR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Inbox;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Abstractions.Stores;
using OrderPro.Modules.Customers.Application.Customers.Commands.CreateRegisteredCustomer;
using OrderPro.Modules.Customers.Application.Customers.Commands.DeleteCustomer;
using OrderPro.Modules.Customers.Application.Customers.Commands.ImportCustomers;
using OrderPro.Modules.Customers.Application.Customers.Commands.UpdateCustomer;
using OrderPro.Modules.Customers.Application.Stores.Commands.CreateMyStore;
using OrderPro.Modules.Customers.Domain.Countries;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMemberships;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMutationReceipts;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreVendorBranches;
using OrderPro.Modules.Customers.Infrastructure;
using OrderPro.Modules.Customers.Infrastructure.Database;
using OrderPro.Modules.Customers.Infrastructure.Inbox;
using OrderPro.Modules.Customers.Infrastructure.Outbox;
using OrderPro.Modules.Customers.Infrastructure.Stores;
using OrderPro.Modules.Identity.IntegrationEvents;
using OrderPro.Modules.Pricing.PublicApi;
using Quartz;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public async Task Store_lease_propagates_database_failure_without_running_checkout()
    {
        await WithDatabaseAsync(async (provider, ct) =>
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            CustomersDbContext context = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();
            var unavailable = new SqlConnectionStringBuilder(context.Database.GetConnectionString())
            {
                InitialCatalog = "OrderProUnavailable_" + Guid.NewGuid().ToString("N")
            };
            bool checkoutCalled = false;
            await Assert.ThrowsAsync<SqlException>(() => CheckoutStoreLease.ExecuteAsync(
                unavailable.ConnectionString, Guid.NewGuid(), Guid.NewGuid(), _ =>
                {
                    checkoutCalled = true;
                    return Task.FromResult(Result.Success(1));
                }, ct));
            Assert.False(checkoutCalled);
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Store_registration_race_keeps_one_store_and_one_vendor_mapping(bool differentPayload)
    {
        var customer = Guid.NewGuid();
        var user = Guid.NewGuid();
        var verification = Guid.NewGuid();
        var postalInquiry = new ConcurrentPostalInquiry(new MyStorePostalInquiryRecord(
            verification, customer, user, "1234567890", "Address", 35.5m, 51.5m, null, null, null, DateTime.UtcNow.AddHours(1)));
        IPricingApi pricing = DispatchProxy.Create<IPricingApi, StoreRegistrationSqlTests.PricingStub>();

        await WithDatabaseAsync(async (provider, ct) =>
        {
            await using AsyncServiceScope owner = provider.CreateAsyncScope();
            CustomersDbContext context = owner.ServiceProvider.GetRequiredService<CustomersDbContext>();
            context.AddRange(NewCustomer(customer), CustomerMembership.Create(user, customer));
            await context.SaveChangesAsync(ct);

            var operation = Guid.NewGuid();
            var command = new CreateMyStoreCommand(
                user, customer, operation, "QA store", "1234567890", null, null, null, verification);

            async Task<Result<CreateMyStoreResponse>> RegisterAsync(CreateMyStoreCommand attemptCommand)
            {
                await using AsyncServiceScope attempt = provider.CreateAsyncScope();
                return await attempt.ServiceProvider.GetRequiredService<ISender>().Send(attemptCommand, ct);
            }

            CreateMyStoreCommand second = differentPayload ? command with { Name = "Different store" } : command;
            Result<CreateMyStoreResponse>[] results = await Task.WhenAll(RegisterAsync(command), RegisterAsync(second));
            if (differentPayload)
            {
                Assert.Single(results, result => result.IsSuccess);
                Assert.Equal(CustomerErrors.IdempotencyConflict, Assert.Single(results, result => result.IsFailure).Error);
            }
            else
            {
                Assert.All(results, result => Assert.True(result.IsSuccess, result.Error.Code));
                Assert.Equal(results[0].Value.Coverage.ToArray(), results[1].Value.Coverage.ToArray());
            }

            int winner = results[0].IsSuccess ? 0 : 1;
            Store persisted = Assert.Single(await context.Set<Store>().AsNoTracking().ToListAsync(ct));
            Assert.Equal(operation, persisted.Id);
            Assert.Equal(winner == 0 ? command.Name : second.Name, persisted.Name);
            Assert.NotNull(persisted.RegistrationFingerprint);
            Assert.Equal(2, ((StoreRegistrationSqlTests.PricingStub)pricing).CoverageCalls);
            Assert.Equal(operation, Assert.Single(await context.Set<StoreVendorBranch>().AsNoTracking().ToListAsync(ct)).StoreId);
        }, services => services
            .AddSingleton<IMyStorePostalInquiryStore>(postalInquiry)
            .AddSingleton(pricing));
    }

    [Fact]
    public async Task Customer_import_commits_and_releases_each_chunk()
    {
        await WithDatabaseAsync(async (provider, ct) =>
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            IServiceProvider services = scope.ServiceProvider;
            CustomersDbContext context = services.GetRequiredService<CustomersDbContext>();
            ImportCustomerItem[] items = [.. Enumerable.Range(1, 201).Select(index =>
                new ImportCustomerItem(Guid.NewGuid(), ImportCustomerActions.Upsert, $"import-{index}", $"CODE-{index}", $"Customer {index}"))];
            int saves = 0;
            context.SavedChanges += (_, _) => saves++;
            Result<ImportCustomersResult> imported =
                await services.GetRequiredService<ISender>().Send(new ImportCustomersCommand(items), ct);

            Assert.True(imported.IsSuccess, imported.Error.Code);
            Assert.Equal(items.Length, imported.Value.Results.Count);
            Assert.All(imported.Value.Results, item => Assert.True(item.Succeeded, item.ErrorCode));
            Assert.Equal(2, saves);
            Assert.Empty(context.ChangeTracker.Entries());
            Assert.Equal(items.Length, await context.Set<Customer>().CountAsync(ct));
        });
    }

    [Fact]
    public async Task Inbox_consumer_and_jobs_use_the_module_write_connection_and_preserve_receipts()
    {
        await WithDatabaseAsync(async (provider, ct) =>
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            IServiceProvider services = scope.ServiceProvider;
            CustomersDbContext context = services.GetRequiredService<CustomersDbContext>();
            IDbConnectionFactory writeFactory =
                services.GetRequiredKeyedService<IDbConnectionFactory>(typeof(CustomersWriteModule));
            await using DbConnection write = await writeFactory.OpenConnectionAsync(ct);
            Assert.Equal(context.Database.GetDbConnection().Database, write.Database);
            Assert.IsType<FailingReadConnectionFactory>(services.GetRequiredService<IDbConnectionFactory>());

            var user = Guid.NewGuid();
            var registration = new CustomerMobileConfirmedIntegrationEvent(
                Guid.NewGuid(), DateTime.UtcNow, user, "First", "Last", "09120000000", "0000006839");
            IntegrationEventConsumer<CustomerMobileConfirmedIntegrationEvent> consumer =
                ActivatorUtilities.CreateInstance<IntegrationEventConsumer<CustomerMobileConfirmedIntegrationEvent>>(services);
            await consumer.Consume(ContextProxy<ConsumeContext<CustomerMobileConfirmedIntegrationEvent>>.Create(
                ct, registration));
            await Assert.ThrowsAsync<SqlException>(() => consumer.Consume(
                ContextProxy<ConsumeContext<CustomerMobileConfirmedIntegrationEvent>>.Create(ct, registration)));

            IJobExecutionContext jobContext = ContextProxy<IJobExecutionContext>.Create(ct);
            await ActivatorUtilities.CreateInstance<ProcessInboxJob>(services).Execute(jobContext);
            InboxMessage inbox = Assert.Single(await context.Set<InboxMessage>().AsNoTracking().ToListAsync(ct));
            Assert.NotNull(inbox.ProcessedOnUtc);
            Assert.Null(inbox.Error);
            InboxMessageConsumer receipt =
                Assert.Single(await context.Set<InboxMessageConsumer>().AsNoTracking().ToListAsync(ct));
            Assert.Equal(registration.Id, receipt.InboxMessageId);
            Assert.Equal(user, Assert.Single(await context.Set<Customer>().AsNoTracking().ToListAsync(ct)).Id);
            OutboxMessage outbox = Assert.Single(await context.Set<OutboxMessage>().AsNoTracking().ToListAsync(ct));
            Assert.Null(outbox.ProcessedOnUtc);

            // Reopen the message while retaining the receipt to exercise replay.
            await context.Set<InboxMessage>().Where(message => message.Id == inbox.Id).ExecuteUpdateAsync(
                change => change.SetProperty(message => message.ProcessedOnUtc, (DateTime?)null), ct);
            await ActivatorUtilities.CreateInstance<ProcessInboxJob>(services).Execute(jobContext);
            Assert.Single(await context.Set<InboxMessageConsumer>().AsNoTracking().ToListAsync(ct));
            Assert.Single(await context.Set<Customer>().AsNoTracking().ToListAsync(ct));
            Assert.Single(await context.Set<OutboxMessage>().AsNoTracking().ToListAsync(ct));

            await ActivatorUtilities.CreateInstance<ProcessOutboxJob>(services).Execute(jobContext);
            OutboxMessage processed = Assert.Single(await context.Set<OutboxMessage>().AsNoTracking().ToListAsync(ct));
            Assert.NotNull(processed.ProcessedOnUtc);
            Assert.Null(processed.Error);
        });
    }

    [Fact]
    public async Task Failed_and_cancelled_transactions_release_staged_customer_receipt_and_outbox()
    {
        await WithDatabaseAsync(async (provider, ct) =>
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            IServiceProvider services = scope.ServiceProvider;
            CustomersDbContext context = services.GetRequiredService<CustomersDbContext>();
            ICustomerRepository customers = services.GetRequiredService<ICustomerRepository>();
            ICustomerMutationReceiptRepository receipts = services.GetRequiredService<ICustomerMutationReceiptRepository>();
            ICustomersUnitOfWork unitOfWork = services.GetRequiredService<ICustomersUnitOfWork>();
            ITransactionExecutor<ICustomersUnitOfWork> executor =
                services.GetRequiredService<ITransactionExecutor<ICustomersUnitOfWork>>();
            var customerId = Guid.NewGuid();
            const string key = "test-atomic-receipt";
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(ct);

            void Stage()
            {
                customers.Add(NewCustomer(customerId));
                receipts.Insert(CustomerMutationReceipt.Create(key, "test-fingerprint", customerId, DateTime.UtcNow));
            }

            Result rejected = await executor.ExecuteAsync(unitOfWork, _ =>
            {
                Stage();
                return Task.FromResult(Result.Failure(CustomerErrors.ConcurrencyConflict));
            }, TransactionIsolation.Serializable, ct);
            Assert.False(rejected.IsSuccess);
            Assert.Empty(context.ChangeTracker.Entries());

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => executor.ExecuteAsync(unitOfWork, async token =>
            {
                Stage();
                await cancellation.CancelAsync();
                token.ThrowIfCancellationRequested();
                return Result.Success();
            }, TransactionIsolation.Serializable, cancellation.Token));
            Assert.Empty(context.ChangeTracker.Entries());
            Assert.Null(context.Database.CurrentTransaction);
            Assert.Null(await receipts.GetByKeyAsync(key, ct));
            Assert.False(await context.Set<Customer>().AnyAsync(ct));
            Assert.False(await context.Set<OutboxMessage>().AnyAsync(ct));

            Assert.True((await executor.ExecuteAsync(unitOfWork, _ =>
            {
                Stage();
                return Task.FromResult(Result.Success());
            }, TransactionIsolation.Serializable, ct)).IsSuccess);
            Assert.Equal(customerId, (await receipts.GetByKeyAsync(key, ct))!.ResourceId);
            Assert.Single(await context.Set<Customer>().AsNoTracking().ToListAsync(ct));
            Assert.Single(await context.Set<OutboxMessage>().AsNoTracking().ToListAsync(ct));
        });
    }

    [Fact]
    public async Task Generic_operations_persist_tracked_changes_and_customer_delete_remains_soft()
    {
        await WithDatabaseAsync(async (provider, ct) =>
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            IServiceProvider services = scope.ServiceProvider;
            CustomersDbContext context = services.GetRequiredService<CustomersDbContext>();
            ICustomersUnitOfWork unitOfWork = services.GetRequiredService<ICustomersUnitOfWork>();
            ICountryRepository countries = services.GetRequiredService<ICountryRepository>();
            ICustomerRepository customers = services.GetRequiredService<ICustomerRepository>();
            Customer customer = NewCustomer(Guid.NewGuid());
            Store store = Store.Create(customer.Id, "Test store", "STORE", DateTime.UtcNow).Value;
            var country = Country.Create("Test country", "TST");

            countries.Add(country);
            customers.Add(customer);
            services.GetRequiredService<IStoreRepository>().Add(store);
            await unitOfWork.SaveChangesAsync(ct);
            int countryId = country.Id;
            context.ChangeTracker.Clear();

            await using AsyncServiceScope staleScope = provider.CreateAsyncScope();
            ICountryRepository staleCountries = staleScope.ServiceProvider.GetRequiredService<ICountryRepository>();
            Country stale = Assert.IsType<Country>(await staleCountries.GetByIdAsync(countryId, ct));
            Country loaded = Assert.IsType<Country>(await countries.GetByIdAsync(countryId, ct));
            loaded.Update("Renamed country", "TST");
            await unitOfWork.SaveChangesAsync(ct);
            context.ChangeTracker.Clear();
            Assert.True(await countries.ExistsAsync(item => item.Id == countryId && item.Name == "Renamed country", ct));
            stale.Update("Stale name", "TST");
            ICustomersUnitOfWork staleUnit = staleScope.ServiceProvider.GetRequiredService<ICustomersUnitOfWork>();
            Result conflict = await staleUnit.SaveWithConcurrencyAsync(CustomerErrors.ConcurrencyConflict, cancellationToken: ct);
            Assert.Equal(CustomerErrors.ConcurrencyConflict, conflict.Error);

            countries.Delete(Assert.IsType<Country>(await countries.GetByIdAsync(countryId, ct)));
            await unitOfWork.SaveChangesAsync(ct);
            Assert.False(await countries.ExistsAsync(item => item.Id == countryId, ct));

            ISender sender = services.GetRequiredService<ISender>();
            var update = new UpdateCustomerCommand(customer.Id, "Renamed customer", true,
                Convert.ToBase64String(customer.RowVersion), "update-test-customer", "", "");
            Assert.True((await sender.Send(update, ct)).IsSuccess);
            Assert.True((await sender.Send(update, ct)).IsSuccess);
            Assert.True(await context.Set<Customer>().AnyAsync(
                item => item.Id == customer.Id && item.Name == update.Name, ct));
            Assert.Single(await context.Set<CustomerMutationReceipt>().ToListAsync(ct));

            Result result = await sender.Send(new DeleteCustomerCommand(customer.Id), ct);
            Assert.True(result.IsSuccess);
            Assert.False(await customers.ExistsUndeletedAsync(customer.Id, ct));
            Assert.True(await context.Set<Customer>().IgnoreQueryFilters().AnyAsync(
                item => item.Id == customer.Id && item.IsDeleted, ct));
            Assert.True(await context.Set<Store>().AnyAsync(item => item.Id == store.Id && !item.IsActive, ct));
        });
    }

    [Fact]
    public async Task Repositories_and_unit_of_work_share_a_context_and_failed_chunks_release_changes()
    {
        await WithDatabaseAsync(async (provider, ct) =>
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            IServiceProvider services = scope.ServiceProvider;
            CustomersDbContext context = services.GetRequiredService<CustomersDbContext>();
            ICustomerRepository repository = services.GetRequiredService<ICustomerRepository>();
            ICustomersUnitOfWork unitOfWork = services.GetRequiredService<ICustomersUnitOfWork>();
            ICustomersBulkImportSession importSession = services.GetRequiredService<ICustomersBulkImportSession>();

            Assert.Same(unitOfWork, services.GetRequiredService<ICustomersUnitOfWork>());
            Assert.Same(context, services.GetRequiredService<CustomersDbContext>());
            Assert.Same(repository, services.GetRequiredService<ICustomerRepository>());
            await using AsyncServiceScope other = provider.CreateAsyncScope();
            Assert.NotSame(context, other.ServiceProvider.GetRequiredService<CustomersDbContext>());
            Assert.NotSame(repository, other.ServiceProvider.GetRequiredService<ICustomerRepository>());

            var first = Guid.NewGuid();
            using (importSession.BeginChunk())
            {
                repository.Add(NewCustomer(first));
                Assert.Single(context.ChangeTracker.Entries<Customer>());
                await unitOfWork.SaveChangesAsync(ct);
            }

            using (importSession.BeginChunk())
            {
                repository.Add(NewCustomer(first));
                CommandWriteException error = await Assert.ThrowsAsync<CommandWriteException>(() =>
                    unitOfWork.SaveWithConcurrencyAsync(
                        CustomerErrors.ConcurrencyConflict, CustomerWriteErrors.RegistrationStoreId,
                        StoreErrors.ConcurrencyConflict, ct));
                Assert.Equal("PK_Customers", error.ConstraintName);
                Assert.Equal(PersistenceFailure.UniqueConstraint, PersistenceExceptionClassifier.Classify(error).Kind);
            }

            Assert.Empty(context.ChangeTracker.Entries());
            using (importSession.BeginChunk())
            {
                repository.Add(NewCustomer(Guid.NewGuid()));
                Assert.True((await unitOfWork.SaveWithConcurrencyAsync(CustomerErrors.ConcurrencyConflict, cancellationToken: ct)).IsSuccess);
            }

            Assert.Equal(2, await context.Set<Customer>().CountAsync(ct));

            ITransactionExecutor<ICustomersUnitOfWork> transactions =
                services.GetRequiredService<ITransactionExecutor<ICustomersUnitOfWork>>();
            Result duplicate = await CustomerWriteErrors.MapAsync(
                token => transactions.ExecuteAsync(unitOfWork, _ =>
                {
                    repository.Add(NewCustomer(first));
                    return Task.FromResult(Result.Success());
                }, TransactionIsolation.Serializable, token),
                CustomerErrors.ConcurrencyConflict,
                CustomerWriteErrors.RegistrationCustomerId,
                CustomerErrors.ConcurrencyConflict,
                ct);
            Assert.Equal(CustomerErrors.ConcurrencyConflict, duplicate.Error);
            Assert.Empty(context.ChangeTracker.Entries());
        });
    }

    [Fact]
    public async Task Only_the_expected_unique_index_maps_to_the_vendor_branch_error()
    {
        await WithDatabaseAsync(async (provider, ct) =>
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            IServiceProvider services = scope.ServiceProvider;
            CustomersDbContext context = services.GetRequiredService<CustomersDbContext>();
            ICustomersUnitOfWork unitOfWork = services.GetRequiredService<ICustomersUnitOfWork>();
            ICustomersBulkImportSession importSession = services.GetRequiredService<ICustomersBulkImportSession>();

            var customerId = Guid.NewGuid();
            var vendorId = Guid.NewGuid();
            Store store = Store.Create(customerId, "A store", "STORE", DateTime.UtcNow).Value;
            context.AddRange(NewCustomer(customerId), store, NewBranch(store.Id));
            await unitOfWork.SaveChangesAsync(ct);

            using (importSession.BeginChunk())
            {
                context.Add(NewBranch(store.Id));
                Result duplicate = await unitOfWork.SaveWithConcurrencyAsync(
                    StoreErrors.ConcurrencyConflict,
                    CustomerWriteErrors.StoreVendorBranch,
                    StoreErrors.VendorAlreadyHasBranch,
                    ct);
                Assert.Equal(StoreErrors.VendorAlreadyHasBranch, duplicate.Error);
            }

            using (importSession.BeginChunk())
            {
                context.Add(NewBranch(Guid.NewGuid()));
                DbUpdateException foreignKey = await Assert.ThrowsAsync<DbUpdateException>(() =>
                    unitOfWork.SaveWithConcurrencyAsync(
                        StoreErrors.ConcurrencyConflict,
                        CustomerWriteErrors.StoreVendorBranch,
                        StoreErrors.VendorAlreadyHasBranch,
                        ct));
                Assert.Equal(PersistenceFailure.Constraint, PersistenceExceptionClassifier.Classify(foreignKey).Kind);
            }

            Assert.Single(await context.Set<StoreVendorBranch>().ToListAsync(ct));

            StoreVendorBranch NewBranch(Guid storeId) =>
                StoreVendorBranch.Create(storeId, vendorId, Guid.NewGuid(), vendorId).Value;
        });
    }

    [Fact]
    public async Task Registration_is_idempotent_and_preserves_a_single_membership()
    {
        using var concurrentClock = new ConcurrentRegistrationClock();
        await WithDatabaseAsync(async (provider, ct) =>
        {
            const string nationalCode = "0000006839";
            var user = Guid.NewGuid();
            var command = new CreateRegisteredCustomerCommand(user, "First", "Last", "09120000000", nationalCode);

            async Task<Result> RegisterAsync()
            {
                await using AsyncServiceScope scope = provider.CreateAsyncScope();
                return await scope.ServiceProvider.GetRequiredService<ISender>().Send(command, ct);
            }

            Result[] results = await Task.WhenAll(RegisterAsync(), RegisterAsync());
            Assert.All(results, result => Assert.True(result.IsSuccess, result.Error.Code));

            await using AsyncServiceScope check = provider.CreateAsyncScope();
            ISender sender = check.ServiceProvider.GetRequiredService<ISender>();
            Assert.True((await sender.Send(command, ct)).IsSuccess);
            Result competing = await sender.Send(command with { UserId = Guid.NewGuid() }, ct);
            Assert.Equal("Customers.RegistrationRequiresReview", competing.Error.Code);
            CustomersDbContext context = check.ServiceProvider.GetRequiredService<CustomersDbContext>();
            Assert.Equal(user, Assert.Single(await context.Set<Customer>().AsNoTracking().ToListAsync(ct)).Id);
            CustomerMembership membership = Assert.Single(await context.Set<CustomerMembership>().AsNoTracking().ToListAsync(ct));
            Assert.Equal(user, membership.UserId);
            Assert.Single(await context.Set<OutboxMessage>().AsNoTracking().ToListAsync(ct));
        }, services => services.AddSingleton<IDateTimeProvider>(concurrentClock));
    }

    private static Customer NewCustomer(Guid id) =>
        Customer.Create(id, "Test customer", id.ToString("N"), "Test", "Customer", "", "", "", "", "", "", 0,
            "", "", null, DateTime.UtcNow).Value;

    private static async Task WithDatabaseAsync(
        Func<ServiceProvider, CancellationToken, Task> test, Action<IServiceCollection>? configure = null)
    {
        string? database = Environment.GetEnvironmentVariable("ORDERPRO_READ_TEST_SQL");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(database), "Requires SQL Server with permission to create a disposable database.");
        CancellationToken ct = TestContext.Current.CancellationToken;
        var settings = new SqlConnectionStringBuilder(database)
        {
            InitialCatalog = "OrderProCommandTest_" + Guid.NewGuid().ToString("N"),
            Pooling = false
        };
        using var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:WriteDatabase"] = settings.ConnectionString,
            ["Customers:Inbox:BatchSize"] = "1"
        };
        IServiceCollection services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IDbConnectionFactory, FailingReadConnectionFactory>()
            .AddSingleton<InsertOutboxMessagesInterceptor>()
            .AddSingleton<IDateTimeProvider, TestClock>()
            .AddApplication([Application.AssemblyReference.Assembly])
            .AddCustomersModule(configuration)
            .Configure<InboxOptions>(configuration.GetSection("Customers:Inbox"))
            .AddSingleton(Microsoft.Extensions.Options.Options.Create(new OutboxOptions { BatchSize = 1 }));
        configure?.Invoke(services);
        await using ServiceProvider provider = services.BuildServiceProvider();

        await using AsyncServiceScope owner = provider.CreateAsyncScope();
        CustomersDbContext context = owner.ServiceProvider.GetRequiredService<CustomersDbContext>();
        await context.Database.EnsureCreatedAsync(ct);
        try
        {
            await test(provider, ct);
        }
        finally
        {
            await context.Database.EnsureDeletedAsync(CancellationToken.None);
        }
    }

    private sealed class TestClock : IDateTimeProvider
    {
        public DateTime Now => UtcNow;
        public DateTime UtcNow => DateTime.UtcNow;
    }

    private sealed class ConcurrentRegistrationClock : IDateTimeProvider, IDisposable
    {
        private readonly Barrier staged = new(2);

        public DateTime Now => UtcNow;

        public DateTime UtcNow
        {
            get
            {
                // Both transactions have read the missing customer before either can attempt the insert.
                Assert.True(staged.SignalAndWait(TimeSpan.FromSeconds(15)));
                return DateTime.UtcNow;
            }
        }

        public void Dispose() => staged.Dispose();
    }

    private sealed class FailingReadConnectionFactory : IDbConnectionFactory
    {
        public ValueTask<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("The read connection must not be used by a Customers write.");
    }

    private sealed class ConcurrentPostalInquiry(MyStorePostalInquiryRecord verificationRecord) : IMyStorePostalInquiryStore
    {
        private readonly TaskCompletionSource bothRead = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int readers;

        public async Task<MyStorePostalInquiryRecord?> GetAsync(Guid verificationId, CancellationToken cancellationToken = default)
        {
            if (Interlocked.Increment(ref readers) == 2)
            {
                bothRead.SetResult();
            }

            await bothRead.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
            return verificationRecord;
        }

        public Task RemoveAsync(Guid verificationId, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SaveAsync(MyStorePostalInquiryRecord record, TimeSpan ttl, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1852", Justification = "DispatchProxy generates a derived type.")]
    internal class ContextProxy<T> : DispatchProxy where T : class
    {
        private CancellationToken cancellationToken;
        private object? message;

        internal static T Create(CancellationToken ct, object? message = null)
        {
            T context = Create<T, ContextProxy<T>>();
            var proxy = (ContextProxy<T>)(object)context;
            proxy.cancellationToken = ct;
            proxy.message = message;
            return context;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => targetMethod?.Name switch
        {
            "get_CancellationToken" => cancellationToken,
            "get_Message" => message,
            _ => throw new NotSupportedException(targetMethod?.Name)
        };
    }
}
