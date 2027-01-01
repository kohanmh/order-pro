using System.Collections.Concurrent;
using System.Reflection;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using Microsoft.Data.SqlClient;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Customers.Application.Stores.Commands.PostalInquiry;
using OrderPro.Modules.Customers.Bootstrapper;
using OrderPro.Modules.Customers.Infrastructure.Database.Commands;
using OrderPro.Modules.Customers.Application.Customers.Commands.CreateRegisteredCustomer;
using OrderPro.Modules.Customers.Application.Customers.Commands.GrantCustomerMembership;
using OrderPro.Modules.Customers.Application.Stores.Commands.CreateMyStore;
using OrderPro.Modules.Customers.Application.Stores.Commands.DeactivateMyStore;
using OrderPro.Modules.Customers.Domain.Countries;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMemberships;
using OrderPro.Modules.Customers.Domain.Provinces;
using OrderPro.Modules.Customers.Domain.Provinces.Cities;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreVendorBranches;
using OrderPro.Modules.Customers.Infrastructure;
using OrderPro.Modules.Customers.Infrastructure.Database;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed class StoreMembershipConcurrencySqlTests
{
    [Fact]
    public async Task Concurrent_store_and_customer_registration_complete_without_deadlock()
    {
        await using TestHost host = await TestHost.CreateAsync();
        for (int iteration = 0; iteration < 50; iteration++)
        {
            SeededCustomer owner = await host.SeedAssignedCustomerAsync();
            var registrant = Guid.NewGuid();
            string nationalCode = UniqueNationalCode();
            CreateMyStoreCommand storeCommand = TestHost.NewStoreCommand(owner);
            var customerCommand = new CreateRegisteredCustomerCommand(
                registrant, "First", "Last", "09120000000", nationalCode);

            Result<CreateMyStoreResponse> storeResult;
            Result customerResult;
            await using (AsyncServiceScope storeScope = host.CreateScope())
            await using (AsyncServiceScope customerScope = host.CreateScope())
            {
                Task<Result<CreateMyStoreResponse>> storeTask = storeScope.ServiceProvider
                    .GetRequiredService<ISender>()
                    .Send(storeCommand, host.Cancellation);
                Task<Result> customerTask = customerScope.ServiceProvider
                    .GetRequiredService<ISender>()
                    .Send(customerCommand, host.Cancellation);
                await Task.WhenAll(storeTask, customerTask);
                storeResult = await storeTask;
                customerResult = await customerTask;
            }

            Assert.True(storeResult.IsSuccess, $"iteration {iteration}: {storeResult.Error.Code}");
            Assert.True(customerResult.IsSuccess, $"iteration {iteration}: {customerResult.Error.Code}");
            await host.AssertStorePersistedOnceAsync(storeCommand.OperationId);
            Assert.Equal(1, await host.CountMembershipsAsync(registrant, registrant));
            await host.CleanupCustomerAsync(owner.CustomerId, storeCommand.OperationId);
            await host.CleanupCustomerAsync(registrant);
        }
    }

    [Fact]
    public async Task Concurrent_join_of_unassigned_file_creates_one_membership()
    {
        await using TestHost host = await TestHost.CreateAsync();
        string nationalCode = UniqueNationalCode();
        Customer file = await host.SeedUnassignedFileAsync(nationalCode);
        var firstUser = Guid.NewGuid();
        var secondUser = Guid.NewGuid();
        try
        {
            await using AsyncServiceScope firstScope = host.CreateScope();
            await using AsyncServiceScope secondScope = host.CreateScope();
            Task<Result> first = firstScope.ServiceProvider.GetRequiredService<ISender>().Send(
                new CreateRegisteredCustomerCommand(firstUser, "First", "Last", "09120000000", nationalCode),
                host.Cancellation);
            Task<Result> second = secondScope.ServiceProvider.GetRequiredService<ISender>().Send(
                new CreateRegisteredCustomerCommand(secondUser, "Other", "User", "09120000001", nationalCode),
                host.Cancellation);
            await Task.WhenAll(first, second);

            Result[] results = [await first, await second];
            Assert.Equal(1, results.Count(result => result.IsSuccess));
            Assert.Equal(1, results.Count(result => result.Error.Code == "Customers.RegistrationRequiresReview"));
            Assert.Equal(1, await host.CountMembershipsForCustomerAsync(file.Id));
        }
        finally
        {
            await host.CleanupCustomerAsync(file.Id);
            await host.CleanupCustomerAsync(firstUser);
            await host.CleanupCustomerAsync(secondUser);
        }
    }

    [Fact]
    public async Task Concurrent_same_operation_id_creates_one_store()
    {
        await using TestHost host = await TestHost.CreateAsync();
        SeededCustomer owner = await host.SeedAssignedCustomerAsync();
        CreateMyStoreCommand command = TestHost.NewStoreCommand(owner);
        try
        {
            await using AsyncServiceScope firstScope = host.CreateScope();
            await using AsyncServiceScope secondScope = host.CreateScope();
            Task<Result<CreateMyStoreResponse>> first = firstScope.ServiceProvider
                .GetRequiredService<ISender>().Send(command, host.Cancellation);
            Task<Result<CreateMyStoreResponse>> second = secondScope.ServiceProvider
                .GetRequiredService<ISender>().Send(command, host.Cancellation);
            await Task.WhenAll(first, second);

            Assert.True((await first).IsSuccess, (await first).Error.Code);
            Assert.True((await second).IsSuccess, (await second).Error.Code);
            Assert.Equal(command.OperationId, (await first).Value.StoreId);
            Assert.Equal(command.OperationId, (await second).Value.StoreId);
            await host.AssertStorePersistedOnceAsync(command.OperationId);
        }
        finally
        {
            await host.CleanupCustomerAsync(owner.CustomerId, command.OperationId);
        }
    }

    [Fact]
    public async Task Concurrent_independent_customers_register_stores()
    {
        await using TestHost host = await TestHost.CreateAsync();
        SeededCustomer firstOwner = await host.SeedAssignedCustomerAsync();
        SeededCustomer secondOwner = await host.SeedAssignedCustomerAsync();
        CreateMyStoreCommand firstCommand = TestHost.NewStoreCommand(firstOwner);
        CreateMyStoreCommand secondCommand = TestHost.NewStoreCommand(secondOwner);
        try
        {
            await using AsyncServiceScope firstScope = host.CreateScope();
            await using AsyncServiceScope secondScope = host.CreateScope();
            Task<Result<CreateMyStoreResponse>> first = firstScope.ServiceProvider
                .GetRequiredService<ISender>().Send(firstCommand, host.Cancellation);
            Task<Result<CreateMyStoreResponse>> second = secondScope.ServiceProvider
                .GetRequiredService<ISender>().Send(secondCommand, host.Cancellation);
            await Task.WhenAll(first, second);

            Assert.True((await first).IsSuccess, (await first).Error.Code);
            Assert.True((await second).IsSuccess, (await second).Error.Code);
            await host.AssertStorePersistedOnceAsync(firstCommand.OperationId);
            await host.AssertStorePersistedOnceAsync(secondCommand.OperationId);
        }
        finally
        {
            await host.CleanupCustomerAsync(firstOwner.CustomerId, firstCommand.OperationId);
            await host.CleanupCustomerAsync(secondOwner.CustomerId, secondCommand.OperationId);
        }
    }

    [Fact]
    public async Task Concurrent_two_stores_for_same_customer_persist_both()
    {
        await using TestHost host = await TestHost.CreateAsync();
        SeededCustomer owner = await host.SeedAssignedCustomerAsync();
        SeededCustomer secondInquiry = await host.SeedInquiryAsync(owner);
        CreateMyStoreCommand firstCommand = TestHost.NewStoreCommand(owner, "QA store A");
        CreateMyStoreCommand secondCommand = TestHost.NewStoreCommand(secondInquiry, "QA store B");
        try
        {
            await using AsyncServiceScope firstScope = host.CreateScope();
            await using AsyncServiceScope secondScope = host.CreateScope();
            Task<Result<CreateMyStoreResponse>> first = firstScope.ServiceProvider
                .GetRequiredService<ISender>().Send(firstCommand, host.Cancellation);
            Task<Result<CreateMyStoreResponse>> second = secondScope.ServiceProvider
                .GetRequiredService<ISender>().Send(secondCommand, host.Cancellation);
            await Task.WhenAll(first, second);

            Assert.True((await first).IsSuccess, (await first).Error.Code);
            Assert.True((await second).IsSuccess, (await second).Error.Code);
            await host.AssertStorePersistedOnceAsync(firstCommand.OperationId);
            await host.AssertStorePersistedOnceAsync(secondCommand.OperationId);
        }
        finally
        {
            await host.CleanupCustomerAsync(owner.CustomerId, firstCommand.OperationId, secondCommand.OperationId);
        }
    }

    [Fact]
    public async Task Replay_after_inquiry_removal_and_conflicting_retry_keep_one_store()
    {
        await using TestHost host = await TestHost.CreateAsync();
        SeededCustomer owner = await host.SeedAssignedCustomerAsync();
        CreateMyStoreCommand command = TestHost.NewStoreCommand(owner);
        try
        {
            await using AsyncServiceScope scope = host.CreateScope();
            ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();
            Result<CreateMyStoreResponse> created = await sender.Send(command, host.Cancellation);
            Assert.True(created.IsSuccess, created.Error.Code);
            Assert.Null(await host.InquiryStore.GetAsync(command.VerificationId, host.Cancellation));

            Result<CreateMyStoreResponse> replay = await sender.Send(command, host.Cancellation);
            Assert.True(replay.IsSuccess, replay.Error.Code);
            Assert.Equal(command.OperationId, replay.Value.StoreId);

            Result<CreateMyStoreResponse> different = await sender.Send(
                command with { Name = "QA store changed" }, host.Cancellation);
            Assert.True(different.IsFailure);
            Assert.Equal(CustomerErrors.IdempotencyConflict, different.Error);
            await host.AssertStorePersistedOnceAsync(command.OperationId);
        }
        finally
        {
            await host.CleanupCustomerAsync(owner.CustomerId, command.OperationId);
        }
    }

    [Fact]
    public async Task Other_user_cannot_reuse_previous_operation()
    {
        await using TestHost host = await TestHost.CreateAsync();
        SeededCustomer owner = await host.SeedAssignedCustomerAsync();
        SeededCustomer other = await host.SeedAssignedCustomerAsync();
        CreateMyStoreCommand command = TestHost.NewStoreCommand(owner);
        try
        {
            await using AsyncServiceScope scope = host.CreateScope();
            ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();
            Assert.True((await sender.Send(command, host.Cancellation)).IsSuccess);

            Result<CreateMyStoreResponse> stolen = await sender.Send(
                command with { UserId = other.UserId, CustomerId = other.CustomerId },
                host.Cancellation);
            Assert.True(stolen.IsFailure);
            await host.AssertStorePersistedOnceAsync(command.OperationId);
            Store stored = await host.GetStoreAsync(command.OperationId);
            Assert.Equal(owner.CustomerId, stored.CustomerId);
        }
        finally
        {
            await host.CleanupCustomerAsync(owner.CustomerId, command.OperationId);
            await host.CleanupCustomerAsync(other.CustomerId);
        }
    }

    [Fact]
    public async Task Deactivate_waits_for_checkout_and_later_checkout_is_rejected()
    {
        await using TestHost host = await TestHost.CreateAsync();
        SeededCustomer owner = await host.SeedAssignedCustomerAsync();
        CreateMyStoreCommand command = TestHost.NewStoreCommand(owner);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var proceed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            await using AsyncServiceScope setup = host.CreateScope();
            Assert.True((await setup.ServiceProvider.GetRequiredService<ISender>()
                .Send(command, host.Cancellation)).IsSuccess);

            await using AsyncServiceScope checkoutScope = host.CreateScope();
            await using AsyncServiceScope deactivateScope = host.CreateScope();
            ICustomerCheckoutApi api = checkoutScope.ServiceProvider.GetRequiredService<ICustomerCheckoutApi>();
            Task<Result<int>> checkout = api.WithActiveStoreAsync(owner.CustomerId, command.OperationId, async token =>
            {
                entered.SetResult();
                await proceed.Task.WaitAsync(token);
                return Result.Success(1);
            }, host.Cancellation);
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5), host.Cancellation);

            Task<Result> deactivate = deactivateScope.ServiceProvider.GetRequiredService<ISender>().Send(
                new DeactivateMyStoreCommand(owner.UserId, owner.CustomerId, command.OperationId),
                host.Cancellation);
            try
            {
                Task first = await Task.WhenAny(deactivate, Task.Delay(200, host.Cancellation));
                Assert.NotSame(deactivate, first);
            }
            finally
            {
                proceed.TrySetResult();
            }

            Assert.Equal(1, (await checkout).Value);
            Assert.True((await deactivate).IsSuccess, (await deactivate).Error.Code);

            Result<int> after = await api.WithActiveStoreAsync<int>(
                owner.CustomerId,
                command.OperationId,
                _ => throw new InvalidOperationException("The order continuation must not run."),
                host.Cancellation);
            Assert.Equal("Stores.Inactive", after.Error.Code);
        }
        finally
        {
            proceed.TrySetResult();
            await host.CleanupCustomerAsync(owner.CustomerId, command.OperationId);
        }
    }

    [Fact]
    public async Task Concurrent_membership_grants_create_one_row()
    {
        await using TestHost host = await TestHost.CreateAsync();
        SeededCustomer owner = await host.SeedAssignedCustomerAsync();
        var extraUser = Guid.NewGuid();
        try
        {
            await using AsyncServiceScope firstScope = host.CreateScope();
            await using AsyncServiceScope secondScope = host.CreateScope();
            var command = new GrantCustomerMembershipCommand(extraUser, owner.CustomerId);
            Task<Result> first = firstScope.ServiceProvider.GetRequiredService<ISender>()
                .Send(command, host.Cancellation);
            Task<Result> second = secondScope.ServiceProvider.GetRequiredService<ISender>()
                .Send(command, host.Cancellation);
            await Task.WhenAll(first, second);

            Assert.True((await first).IsSuccess, (await first).Error.Code);
            Assert.True((await second).IsSuccess, (await second).Error.Code);
            Assert.Equal(1, await host.CountMembershipsAsync(extraUser, owner.CustomerId));
        }
        finally
        {
            await host.CleanupCustomerAsync(owner.CustomerId);
        }
    }

    [Fact]
    public async Task Concurrent_store_registration_and_membership_grant_on_same_customer()
    {
        await using TestHost host = await TestHost.CreateAsync();
        SeededCustomer owner = await host.SeedAssignedCustomerAsync();
        var extraUser = Guid.NewGuid();
        CreateMyStoreCommand command = TestHost.NewStoreCommand(owner);
        try
        {
            await using AsyncServiceScope storeScope = host.CreateScope();
            await using AsyncServiceScope membershipScope = host.CreateScope();
            Task<Result<CreateMyStoreResponse>> storeTask = storeScope.ServiceProvider
                .GetRequiredService<ISender>().Send(command, host.Cancellation);
            Task<Result> membershipTask = membershipScope.ServiceProvider
                .GetRequiredService<ISender>()
                .Send(new GrantCustomerMembershipCommand(extraUser, owner.CustomerId), host.Cancellation);
            await Task.WhenAll(storeTask, membershipTask);

            Assert.True((await storeTask).IsSuccess, (await storeTask).Error.Code);
            Assert.True((await membershipTask).IsSuccess, (await membershipTask).Error.Code);
            await host.AssertStorePersistedOnceAsync(command.OperationId);
            Assert.Equal(1, await host.CountMembershipsAsync(extraUser, owner.CustomerId));
        }
        finally
        {
            await host.CleanupCustomerAsync(owner.CustomerId, command.OperationId);
        }
    }

    private static string UniqueNationalCode() =>
        Guid.NewGuid().ToString("N")[..10];

    private sealed record SeededCustomer(Guid UserId, Guid CustomerId, Guid VerificationId);

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Major Code Smell", "S3453", Justification = "Test host is created through CreateAsync.")]
    private sealed class TestHost : IAsyncDisposable
    {
        private readonly ServiceProvider _services;
        private readonly ConfigurationManager _configuration;
        private readonly AsyncServiceScope _scope;
        private readonly CustomersDbContext _context;
        private readonly int _cityId;
        private readonly bool _ownsDatabase;

        private TestHost(
            ServiceProvider services,
            ConfigurationManager configuration,
            AsyncServiceScope scope,
            CustomersDbContext context,
            ConcurrentInquiryStore inquiryStore,
            int cityId,
            bool ownsDatabase, CancellationToken cancellation)
        {
            _services = services;
            _configuration = configuration;
            _scope = scope;
            _context = context;
            InquiryStore = inquiryStore;
            _cityId = cityId;
            _ownsDatabase = ownsDatabase;
            Cancellation = cancellation;
        }

        public ConcurrentInquiryStore InquiryStore { get; }
        public CancellationToken Cancellation { get; }

        public static async Task<TestHost> CreateAsync()
        {
            string? database = Environment.GetEnvironmentVariable("ORDERPRO_COVERAGE_QA_SQL");
            bool ownsDatabase = string.IsNullOrWhiteSpace(database);
            if (ownsDatabase)
            {
                string? disposable = Environment.GetEnvironmentVariable("ORDERPRO_READ_TEST_SQL");
                Assert.SkipWhen(string.IsNullOrWhiteSpace(disposable), "Requires a disposable SQL Server connection or a migrated test database.");
                database = new SqlConnectionStringBuilder(disposable)
                {
                    InitialCatalog = $"OrderProMembershipTest_{Guid.NewGuid():N}",
                    Pooling = false
                }.ConnectionString;
            }
            Assert.NotNull(database);
            CancellationToken ct = TestContext.Current.CancellationToken;
            var configuration = new ConfigurationManager
            {
                ["ConnectionStrings:WriteDatabase"] = database,
                ["ConnectionStrings:ReadDatabase"] = CustomersSqlFixture.ReadConnectionString(new SqlConnectionStringBuilder(database).InitialCatalog)
            };
            IPricingQueryApi pricing = DispatchProxy.Create<IPricingQueryApi, PricingStub>();
            var inquiryStore = new ConcurrentInquiryStore();
            ServiceProvider services = new ServiceCollection()
                .AddLogging()
                .AddSingleton<IConfiguration>(configuration)
                .AddSingleton(pricing)
                .AddSingleton<IPricingCoverageApi>(pricing)
                .AddSingleton<InsertOutboxMessagesInterceptor>()
                .AddSingleton<IDateTimeProvider, TestClock>()
                .AddApplication([System.Reflection.Assembly.Load("OrderPro.Modules.Customers.Application")])
                .AddCustomersModule(configuration)
                .AddKeyedScoped<IDbConnectionFactory>(typeof(CustomersQueryModule), (_, _) => new DbConnectionFactory(database))
                .AddSingleton<IMyStorePostalInquiryStore>(inquiryStore)
                .BuildServiceProvider();
            AsyncServiceScope scope = services.CreateAsyncScope();
            CustomersDbContext context = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();
            try
            {
                if (ownsDatabase)
                {
                    await context.Database.MigrateAsync(ct);
                }
                string code = Guid.NewGuid().ToString("N");
                var country = Country.Create("Coverage QA", code[..3]);
                context.Add(country);
                await new CustomersUnitOfWork(context).SaveChangesAsync(ct);
                var province = Province.Create(country.Id, "Province QA", code[..3]);
                context.Add(province);
                await new CustomersUnitOfWork(context).SaveChangesAsync(ct);
                var city = City.Create(province.Id, "City QA");
                context.Add(city);
                await new CustomersUnitOfWork(context).SaveChangesAsync(ct);
                context.ChangeTracker.Clear();
                return new TestHost(services, configuration, scope, context, inquiryStore, city.Id, ownsDatabase, ct);
            }
            catch
            {
                try
                {
                    if (ownsDatabase)
                    {
                        await context.Database.EnsureDeletedAsync(CancellationToken.None);
                    }
                }
                finally
                {
                    await scope.DisposeAsync();
                    await services.DisposeAsync();
                    configuration.Dispose();
                }
                throw;
            }
        }

        public AsyncServiceScope CreateScope() => _services.CreateAsyncScope();

        public async Task<SeededCustomer> SeedAssignedCustomerAsync()
        {
            string code = Guid.NewGuid().ToString("N");
            Customer customer = Customer.Create(
                "Store QA", code, "", "", UniqueNationalCode(), "", "", "", "", "", 0, "", "", null, DateTime.UtcNow).Value;
            var user = Guid.NewGuid();
            _context.AddRange(customer, CustomerMembership.Create(user, customer.Id));
            await new CustomersUnitOfWork(_context).SaveChangesAsync(Cancellation);
            _context.ChangeTracker.Clear();
            var verificationId = Guid.NewGuid();
            InquiryStore.Set(new MyStorePostalInquiryRecord(
                verificationId,
                customer.Id,
                user,
                "1234567890",
                "Address",
                35.5m,
                51.5m,
                _cityId,
                "Province QA",
                "City QA",
                DateTime.UtcNow.AddHours(1)));
            return new SeededCustomer(user, customer.Id, verificationId);
        }

        public Task<SeededCustomer> SeedInquiryAsync(SeededCustomer owner)
        {
            var verificationId = Guid.NewGuid();
            InquiryStore.Set(new MyStorePostalInquiryRecord(
                verificationId,
                owner.CustomerId,
                owner.UserId,
                "1234567890",
                "Address",
                35.5m,
                51.5m,
                _cityId,
                "Province QA",
                "City QA",
                DateTime.UtcNow.AddHours(1)));
            return Task.FromResult(owner with { VerificationId = verificationId });
        }

        public async Task<Customer> SeedUnassignedFileAsync(string nationalCode)
        {
            string code = Guid.NewGuid().ToString("N");
            Customer file = Customer.Create(
                "Imported file", code, "", "", nationalCode, "", "", "", "", "", 350, "", "", null, DateTime.UtcNow).Value;
            _context.Add(file);
            await new CustomersUnitOfWork(_context).SaveChangesAsync(Cancellation);
            _context.ChangeTracker.Clear();
            return file;
        }

        public static CreateMyStoreCommand NewStoreCommand(SeededCustomer owner, string name = "QA store") =>
            new(
                owner.UserId,
                owner.CustomerId,
                Guid.NewGuid(),
                name,
                "1234567890",
                null,
                null,
                null,
                owner.VerificationId);

        public async Task AssertStorePersistedOnceAsync(Guid storeId)
        {
            Assert.Equal(1, await _context.Set<Store>().CountAsync(row => row.Id == storeId, Cancellation));
            Assert.Equal(1, await _context.Set<StoreVendorBranch>().CountAsync(row => row.StoreId == storeId, Cancellation));
        }

        public Task<int> CountMembershipsAsync(Guid userId, Guid customerId) =>
            _context.Set<CustomerMembership>().CountAsync(
                row => row.UserId == userId && row.CustomerId == customerId, Cancellation);

        public Task<int> CountMembershipsForCustomerAsync(Guid customerId) =>
            _context.Set<CustomerMembership>().CountAsync(row => row.CustomerId == customerId, Cancellation);

        public Task<Store> GetStoreAsync(Guid storeId) =>
            _context.Set<Store>().AsNoTracking().SingleAsync(row => row.Id == storeId, Cancellation);

        public async Task CleanupCustomerAsync(Guid customerId, params Guid[] storeIds)
        {
            if (storeIds.Length > 0)
            {
                await DeleteWithDeadlockRetryAsync(
                    () => _context.Set<StoreVendorBranch>().Where(row => storeIds.Contains(row.StoreId))
                        .ExecuteDeleteAsync(Cancellation));
                await DeleteWithDeadlockRetryAsync(
                    () => _context.Set<Store>().Where(row => storeIds.Contains(row.Id)).ExecuteDeleteAsync(Cancellation));
            }

            await DeleteWithDeadlockRetryAsync(
                () => _context.Set<CustomerMembership>()
                    .Where(row => row.CustomerId == customerId || row.UserId == customerId)
                    .ExecuteDeleteAsync(Cancellation));
            await DeleteWithDeadlockRetryAsync(
                () => _context.Set<Customer>().Where(row => row.Id == customerId).ExecuteDeleteAsync(Cancellation));
        }

        private async Task DeleteWithDeadlockRetryAsync(Func<Task<int>> delete)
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
                    await Task.Delay(20 * attempt, Cancellation);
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

        public async ValueTask DisposeAsync()
        {
            try
            {
                if (_ownsDatabase)
                {
                    await _context.Database.EnsureDeletedAsync(CancellationToken.None);
                }
            }
            finally
            {
                await _scope.DisposeAsync();
                await _services.DisposeAsync();
                _configuration.Dispose();
            }
        }
    }

    private sealed class ConcurrentInquiryStore : IMyStorePostalInquiryStore
    {
        private readonly ConcurrentDictionary<Guid, MyStorePostalInquiryRecord> _records = new();

        public void Set(MyStorePostalInquiryRecord record) => _records[record.VerificationId] = record;

        public Task<MyStorePostalInquiryRecord?> GetAsync(Guid verificationId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_records.TryGetValue(verificationId, out MyStorePostalInquiryRecord? record) ? record : null);

        public Task RemoveAsync(Guid verificationId, CancellationToken cancellationToken = default)
        {
            _records.TryRemove(verificationId, out _);
            return Task.CompletedTask;
        }

        public Task SaveAsync(MyStorePostalInquiryRecord record, TimeSpan ttl, CancellationToken cancellationToken = default)
        {
            _records[record.VerificationId] = record;
            return Task.CompletedTask;
        }
    }

    private sealed class TestClock : IDateTimeProvider
    {
        public DateTime Now => UtcNow;
        public DateTime UtcNow => DateTime.UtcNow;
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1852", Justification = "DispatchProxy generates the derived type at runtime.")]
    internal class PricingStub : DispatchProxy
    {
        private readonly PricingVendorBranchLookup _branch =
            new(Guid.NewGuid(), "Branch", "B01", Guid.NewGuid(), "Vendor", true);

        protected override object Invoke(MethodInfo? targetMethod, object?[]? args) =>
            targetMethod?.Name switch
            {
                nameof(IPricingQueryApi.LookupVendorBranchesAsync) => Task.FromResult<IReadOnlyList<PricingVendorBranchLookup>>([_branch]),
                nameof(IPricingQueryApi.MatchCoverageAsync) => Task.FromResult(Result.Success(Matches())),
                _ => throw new NotSupportedException(targetMethod?.Name)
            };

        private IReadOnlyList<PricingCoverageMatch> Matches()
        {
            PricingCoverageMatch selected = new(_branch.VendorId, _branch.VendorName, 1, _branch.Id, _branch.Name);
            return [selected, new(Guid.NewGuid(), "Outside", 0, null, null), new(Guid.NewGuid(), "Boundary", 2, null, null)];
        }
    }
}
