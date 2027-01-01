using OrderPro.Modules.Customers.Infrastructure.Database.Commands;
using OrderPro.Modules.Customers.Application.Integrations.Pricing;
using OrderPro.Modules.Customers.Application.CustomerCategories.Queries.List;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomerCreditLedger;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetOrderableBranches;
using OrderPro.Modules.Customers.Application.Geography.Cities.Queries.GetCities;
using OrderPro.Modules.Customers.Application.Geography.Countries.Queries.GetCountries;
using OrderPro.Modules.Customers.Application.Geography.Provinces.Queries.GetProvinces;
using OrderPro.Modules.Customers.Application.StoreCategories.Queries.List;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetAdminStoreVendorBranches;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStore;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStores;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendors;
using OrderPro.Modules.Customers.Domain.Provinces;
using OrderPro.Modules.Customers.Domain.Provinces.Cities;
using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Domain.VendorBranchAccessRequests;
using OrderPro.Modules.Customers.Application.VendorBranchAccessRequests.Queries.GetLatestVendorBranchAccessRequestStatus;
using OrderPro.Modules.Customers.Application.VendorBranchAccessRequests.Queries.GetVendorBranchAccessRequests;
using OrderPro.Modules.Customers.Domain.Stores.StoreMethodRestrictions;
using System.Data.Common;
using System.Reflection;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using MassTransit;
using MediatR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Inbox;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.Customers.Application.Customers.Commands.Import;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.VendorBranchAccessRequests.Queries;
using OrderPro.Modules.Customers.Application.Stores.Commands.PostalInquiry;
using OrderPro.Modules.Customers.Application.Customers.Commands.CreateRegisteredCustomer;
using OrderPro.Modules.Customers.Application.Customers.Commands.DeleteCustomer;
using OrderPro.Modules.Customers.Application.Customers.Commands.ImportCustomers;
using OrderPro.Modules.Customers.Application.Customers.Commands.UpdateCustomer;
using OrderPro.Modules.Customers.Application.Stores.Commands.CreateMyStore;
using OrderPro.Modules.Customers.Domain.Countries;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMemberships;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreVendorBranches;
using OrderPro.Modules.Customers.Bootstrapper;
using OrderPro.Modules.Customers.Infrastructure;
using OrderPro.Modules.Customers.Infrastructure.Database;
using ICustomerCheckoutApi = OrderPro.Modules.Customers.PublicApi.ICustomerCheckoutApi;
using OrderPro.Modules.Identity.IntegrationEvents;
using OrderPro.Modules.Pricing.PublicApi;

using ProvincePageItem = OrderPro.Modules.Customers.Application.Geography.Provinces.Queries.GetProvinces.ProvinceResponse;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    private static readonly string[] CorruptCoverageSnapshots = ["[", "[null]", "[{}]"];

    [Fact]
    public async Task Store_detail_maps_all_grids_and_preserves_null_city_and_not_found()
    {
        await WithDatabaseAsync(async (provider, ct) =>
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            CustomersDbContext context = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();
            ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();
            var country = Country.Create("Iran", "IRN");
            context.Add(country);
            await new CustomersUnitOfWork(context).SaveChangesAsync(ct);
            var province = Province.Create(country.Id, "Tehran", "THR");
            context.Add(province);
            await new CustomersUnitOfWork(context).SaveChangesAsync(ct);
            var city = City.Create(province.Id, "Tehran");
            Customer customer = NewCustomer(Guid.NewGuid());
            context.AddRange(city, customer);
            await new CustomersUnitOfWork(context).SaveChangesAsync(ct);
            var category = StoreCategory.Create("Retail", 0m, false);
            Store assigned = Store.Create(customer.Id, "With city", "1", DateTime.UtcNow, cityId: city.Id).Value;
            Store unassigned = Store.Create(customer.Id, "Without city", "2", DateTime.UtcNow).Value;
            assigned.ReplaceCategories([category.Id]);
            var paymentMethod = Guid.NewGuid();
            context.AddRange(category, assigned, unassigned,
                StoreMethodRestriction.Create(StoreMethodScope.Store, assigned.Id, StoreMethodKind.Payment, paymentMethod));
            await new CustomersUnitOfWork(context).SaveChangesAsync(ct);

            StoreResponse response = (await sender.Send(new GetStoreQuery(assigned.Id), ct)).Value;
            Assert.Equal(new StoreCityResponse(city.Id, city.Name), response.City);
            Assert.Equal(customer.Id, response.Customer.Id);
            Assert.Equal(category.Id, Assert.Single(response.Categories).Id);
            Assert.Equal(paymentMethod, Assert.Single(response.AllowedPaymentMethodIds));
            Assert.Equal(8, Convert.FromBase64String(response.RowVersion).Length);
            Assert.Null((await sender.Send(new GetStoreQuery(unassigned.Id), ct)).Value.City);
            var missingId = Guid.NewGuid();
            Assert.Equal(StoreErrors.NotFound(missingId), (await sender.Send(new GetStoreQuery(missingId), ct)).Error);

            PaginatedResult<CityResponse> cities = (await sender.Send(new GetCitiesQuery(1, 25, country.Id, province.Id), ct)).Value;
            Assert.Equal(province.Id, Assert.Single(cities.Items).Province?.Id);
            PaginatedResult<ProvincePageItem> provinces = (await sender.Send(new GetProvincesQuery(1, 25, country.Id), ct)).Value;
            Assert.Equal(country.Id, Assert.Single(provinces.Items).Country?.Id);

            var user = Guid.NewGuid();
            Assert.Equal(CustomerErrors.NotFound(customer.Id),
                (await sender.Send(new GetOrderableBranchesQuery(user, customer.Id, assigned.Id), ct)).Error);
            context.Add(CustomerMembership.Create(user, customer.Id));
            await new CustomersUnitOfWork(context).SaveChangesAsync(ct);
            Assert.True((await sender.Send(new GetOrderableBranchesQuery(user, customer.Id, assigned.Id), ct)).IsSuccess);
        }, useReadDatabase: true);
    }

    [Fact]
    public async Task Nine_sql_pages_support_offsets_larger_than_int32()
    {
        await WithDatabaseAsync(async (provider, ct) =>
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();
            const int page = int.MaxValue;
            const int size = 25;
            Assert.Empty((await sender.Send(new GetCustomerCategoriesQuery(page, size), ct)).Value.Items);
            Assert.Empty((await sender.Send(new GetCustomerCreditLedgerQuery(null, page, size), ct)).Value.Items);
            Assert.Empty((await sender.Send(new GetCitiesQuery(page, size, null, null), ct)).Value.Items);
            Assert.Empty((await sender.Send(new GetCountriesQuery(page, size), ct)).Value.Items);
            Assert.Empty((await sender.Send(new GetProvincesQuery(page, size, null), ct)).Value.Items);
            Assert.Empty((await sender.Send(new GetStoreCategoriesQuery(page, size), ct)).Value.Items);
            Assert.Empty((await sender.Send(new GetStoresQuery(page, size, null), ct)).Value.Items);
            Assert.Empty((await sender.Send(new GetStoreVendorsQuery(page, size), ct)).Value.Items);
            Assert.Empty((await sender.Send(new GetAdminStoreVendorBranchesQuery(page, size), ct)).Value.Items);
        }, services => services.AddSingleton<IPricingClient, EmptyPricingClient>()
            .AddSingleton<IPricingVendorDirectoryApi, ImportBenchmarkPricing>()
            .AddSingleton(DispatchProxy.Create<IPricingQueryApi, StoreRegistrationSqlTests.PricingStub>()), useReadDatabase: true);
    }

    [Fact]
    public async Task Vendor_request_search_returns_the_same_rows_for_persian_and_arabic_input()
    {
        await WithDatabaseAsync(async (provider, ct) =>
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            CustomersDbContext context = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();
            var customerId = Guid.NewGuid();
            var vendorId = Guid.NewGuid();
            DateTime now = DateTime.UtcNow;
            Store matching = Store.Create(customerId, "نمایندگی کیان 123", "MATCH", now).Value;
            Store different = Store.Create(customerId, "نمایندگی دیگر", "OTHER", now).Value;
            VendorBranchAccessRequest expected = VendorBranchAccessRequest.Create(
                Guid.NewGuid(), customerId, matching.Id, vendorId, now).Value;
            context.AddRange(NewCustomer(customerId), matching, different, expected, VendorBranchAccessRequest.Create(
                Guid.NewGuid(), customerId, different.Id, vendorId, now).Value);
            await new CustomersUnitOfWork(context).SaveChangesAsync(ct);

            IVendorBranchAccessRequestsQueryRepository repository =
                scope.ServiceProvider.GetRequiredService<IVendorBranchAccessRequestsQueryRepository>();
            (int persianCount, IReadOnlyList<VendorBranchAccessRequestRow> persian) = await repository.GetVendorBranchAccessRequestsAsync(
                null, null, "کیان123", null, true, true, 1, 25, ct);
            (int arabicCount, IReadOnlyList<VendorBranchAccessRequestRow> arabic) = await repository.GetVendorBranchAccessRequestsAsync(
                null, null, " كِي‌ان ۱۲٣ ", null, true, false, 1, 25, ct);
            Assert.Equal(1, persianCount);
            Assert.Equal(1, arabicCount);
            Assert.Equal(expected.Id, Assert.Single(persian).Id);
            Assert.Equal(expected.Id, Assert.Single(arabic).Id);

            ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();
            Result<VendorBranchAccessRequestStatus?> latest = await sender.Send(new GetLatestVendorBranchAccessRequestStatusQuery(matching.Id, customerId, vendorId), ct);
            Assert.Equal(VendorBranchAccessRequestStatus.Pending, latest.Value);
        }, useReadDatabase: true);
    }

    private sealed class EmptyPricingClient : IPricingClient
    {
        public Task<IReadOnlyList<VendorResponse>> GetVendorsAsync(
            IReadOnlyCollection<Guid> vendorIds, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<VendorBranchLookup>> GetVendorBranchesAsync(
            IReadOnlyCollection<Guid> vendorBranchIds, CancellationToken cancellationToken = default)
        {
            Assert.Empty(vendorBranchIds);
            return Task.FromResult<IReadOnlyList<VendorBranchLookup>>([]);
        }

        public Task<IReadOnlyList<ActiveVendorCatalogItem>> ListActiveVendorsAsync(CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    [Fact]
    public async Task Store_lease_propagates_database_failure_without_running_checkout()
    {
        await WithDatabaseAsync(async (provider, ct) =>
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            ICustomerCheckoutApi checkout = scope.ServiceProvider.GetRequiredService<ICustomerCheckoutApi>();
            bool checkoutCalled = false;
            await Assert.ThrowsAsync<SqlException>(() => checkout.WithActiveStoreAsync(
                Guid.NewGuid(), Guid.NewGuid(), _ =>
                {
                    checkoutCalled = true;
                    return Task.FromResult(Result.Success(1));
                }, ct));
            Assert.False(checkoutCalled);
        }, services => services.AddKeyedScoped<IDbConnectionFactory>(typeof(CustomersQueryModule), (provider, _) =>
        {
            CustomersDbContext context = provider.GetRequiredService<CustomersDbContext>();
            var unavailable = new SqlConnectionStringBuilder(context.Database.GetConnectionString())
            {
                InitialCatalog = "OrderProUnavailable_" + Guid.NewGuid().ToString("N")
            };
            return new DbConnectionFactory(unavailable.ConnectionString);
        }));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Store_registration_race_keeps_one_store_and_one_vendor_mapping(bool differentPayload, bool differentOperation)
    {
        var customer = Guid.NewGuid();
        var user = Guid.NewGuid();
        var verification = Guid.NewGuid();
        var postalInquiry = new ConcurrentPostalInquiry(new MyStorePostalInquiryRecord(
            verification, customer, user, "1234567890", "Address", 35.5m, 51.5m, null, null, null, DateTime.UtcNow.AddHours(1)));
        IPricingQueryApi pricing = DispatchProxy.Create<IPricingQueryApi, StoreRegistrationSqlTests.PricingStub>();

        await WithDatabaseAsync(async (provider, ct) =>
        {
            await using AsyncServiceScope owner = provider.CreateAsyncScope();
            CustomersDbContext context = owner.ServiceProvider.GetRequiredService<CustomersDbContext>();
            context.AddRange(NewCustomer(customer), CustomerMembership.Create(user, customer));
            await new CustomersUnitOfWork(context).SaveChangesAsync(ct);

            var operation = Guid.NewGuid();
            var command = new CreateMyStoreCommand(
                user, customer, operation, "QA store", "1234567890", null, null, null, verification);

            async Task<Result<CreateMyStoreResponse>> RegisterAsync(CreateMyStoreCommand attemptCommand)
            {
                await using AsyncServiceScope attempt = provider.CreateAsyncScope();
                return await attempt.ServiceProvider.GetRequiredService<ISender>().Send(attemptCommand, ct);
            }

            CreateMyStoreCommand second = differentPayload ? command with { Name = "Different store" } : command;
            if (differentOperation)
            {
                second = second with { OperationId = Guid.NewGuid() };
            }

            Result<CreateMyStoreResponse>[] results = await Task.WhenAll(RegisterAsync(command), RegisterAsync(second));
            if (differentPayload || differentOperation)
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
            CreateMyStoreCommand winningCommand = winner == 0 ? command : second;
            Store persisted = Assert.Single(await context.Set<Store>().AsNoTracking().ToListAsync(ct));
            Assert.Equal(winningCommand.OperationId, persisted.Id);
            Assert.Equal(winningCommand.Name, persisted.Name);
            Assert.NotNull(persisted.RegistrationFingerprint);
            IdempotencyRecord consumption = Assert.Single(await context.Set<IdempotencyRecord>().AsNoTracking()
                .Where(row => row.OperationName == "customers.consume-store-verification").ToListAsync(ct));
            Assert.Equal(verification.ToString("D"), consumption.IdempotencyKey);
            Assert.Equal(persisted.Id, consumption.ResourceId);
            Assert.NotNull(consumption.CompletedAtUtc);
            Assert.Single(await context.Set<IdempotencyRecord>().AsNoTracking()
                .Where(row => row.OperationName == "customers.create-my-store").ToListAsync(ct));
            await using AsyncServiceScope verificationScope = provider.CreateAsyncScope();
            CustomersDbContext committed = verificationScope.ServiceProvider.GetRequiredService<CustomersDbContext>();
            Assert.Empty(await committed.Database.SqlQuery<int>($"""SELECT 1 AS [Value] FROM customers.OutboxMessages""").ToListAsync(ct));
            string[] committedState = await SnapshotCustomersAsync(provider, ct);
            int pricingCalls = ((StoreRegistrationSqlTests.PricingStub)pricing).CoverageCalls;
            Result<CreateMyStoreResponse> replay = await RegisterAsync(winningCommand);
            Assert.True(replay.IsSuccess, replay.Error.Code);
            Assert.Equal(persisted.Id, replay.Value.StoreId);
            Assert.Equal(pricingCalls, ((StoreRegistrationSqlTests.PricingStub)pricing).CoverageCalls);
            Assert.Equal(committedState, await SnapshotCustomersAsync(provider, ct));
            Assert.Equal(persisted.Id, Assert.Single(await context.Set<StoreVendorBranch>().AsNoTracking().ToListAsync(ct)).StoreId);
            Assert.StartsWith("v2:", persisted.RegistrationFingerprint, StringComparison.Ordinal);
            string previousFingerprint = Convert.ToHexStringLower(Convert.FromBase64String(persisted.RegistrationFingerprint[3..]));
            // Reconstruct untagged JSON-era persisted registration and its linked operation/verification receipts.
            await committed.Database.ExecuteSqlInterpolatedAsync($"UPDATE customers.Stores SET RegistrationFingerprint={previousFingerprint} WHERE Id={persisted.Id}", ct);
            await committed.Database.ExecuteSqlInterpolatedAsync($"UPDATE customers.IdempotencyRecords SET Fingerprint={previousFingerprint} WHERE ResourceId={persisted.Id} AND OperationName IN ('customers.create-my-store','customers.consume-store-verification')", ct);
            Assert.Equal(previousFingerprint, (await committed.Set<Store>().AsNoTracking().SingleAsync(row => row.Id == persisted.Id, ct)).RegistrationFingerprint);
            Assert.Equal(2, await committed.Set<IdempotencyRecord>().AsNoTracking().CountAsync(row => row.ResourceId == persisted.Id && row.Fingerprint == previousFingerprint, ct));
            string[] previousState = await SnapshotCustomersAsync(provider, ct);
            Result<CreateMyStoreResponse> previousReplay = await RegisterAsync(winningCommand);
            Assert.True(previousReplay.IsSuccess, previousReplay.Error.Code);
            Assert.Equal(persisted.Id, previousReplay.Value.StoreId);
            Assert.Equal(CustomerErrors.IdempotencyConflict, (await RegisterAsync(winningCommand with { Name = "Changed after upgrade" })).Error);
            Assert.Equal(pricingCalls, ((StoreRegistrationSqlTests.PricingStub)pricing).CoverageCalls);
            Assert.Equal(previousState, await SnapshotCustomersAsync(provider, ct));
            int inquiryReads = postalInquiry.ReadCount;
            foreach (string corrupted in CorruptCoverageSnapshots)
            {
                await committed.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE customers.Stores SET InitialCoverage={corrupted} WHERE Id={persisted.Id}", ct);
                string[] damagedState = await SnapshotCustomersAsync(provider, ct);
                Assert.Equal(CustomerErrors.IdempotencyConflict, (await RegisterAsync(winningCommand)).Error);
                Assert.Equal(damagedState, await SnapshotCustomersAsync(provider, ct));
                Assert.Equal(pricingCalls, ((StoreRegistrationSqlTests.PricingStub)pricing).CoverageCalls);
                Assert.Equal(inquiryReads, postalInquiry.ReadCount);
            }
        }, services => services
            .AddSingleton<IMyStorePostalInquiryStore>(postalInquiry)
            .AddSingleton(pricing).AddSingleton<IPricingCoverageApi>(pricing));
    }

    [Fact]
    public Task Registration_commit_failure_rolls_back_both_receipts_and_allows_retry()
    {
        var interruption = new CustomerCommitInterruption();
        var inquiry = new StoreRegistrationSqlTests.TestMyStorePostalInquiryStore();
        IPricingQueryApi pricing = DispatchProxy.Create<IPricingQueryApi, StoreRegistrationSqlTests.PricingStub>();
        return WithDatabaseAsync(async (provider, ct) =>
        {
            var customer = Guid.NewGuid();
            var actor = Guid.NewGuid();
            var operation = Guid.NewGuid();
            var verification = Guid.NewGuid();
            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                CustomersDbContext db = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();
                db.AddRange(NewCustomer(customer), CustomerMembership.Create(actor, customer));
                await new CustomersUnitOfWork(db).SaveChangesAsync(ct);
            }

            inquiry.Set(new(verification, customer, actor, "1234567890", "Address", 35.5m, 51.5m, null, null, null, DateTime.UtcNow.AddHours(1)));
            var command = new CreateMyStoreCommand(actor, customer, operation, "QA store", "1234567890", null, null, null, verification);
            string[] before = await SnapshotCustomersAsync(provider, ct);
            interruption.Armed = true;
            InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
                () => SendCommandAsync(provider, command, ct));
            Assert.Equal(CustomerCommitInterruption.Message, error.Message);
            Assert.Equal(2, interruption.PendingRows.Third);
            Assert.Equal(before, await SnapshotCustomersAsync(provider, ct));

            Result<CreateMyStoreResponse> retry = await SendCommandAsync(provider, command, ct);
            Assert.True(retry.IsSuccess, retry.Error.Code);
            Assert.Equal(operation, retry.Value.StoreId);
            string[] after = await SnapshotCustomersAsync(provider, ct);
            Assert.NotEqual(before, after);
            await using AsyncServiceScope committedScope = provider.CreateAsyncScope();
            CustomersDbContext committed = committedScope.ServiceProvider.GetRequiredService<CustomersDbContext>();
            Assert.Equal(operation, Assert.Single(await committed.Set<Store>().AsNoTracking().ToListAsync(ct)).Id);
            Assert.Equal(2, await committed.Set<IdempotencyRecord>().CountAsync(ct));
            Assert.Empty(await committed.Database.SqlQuery<int>($"""SELECT 1 AS [Value] FROM customers.OutboxMessages""").ToListAsync(ct));
            Assert.Equal(CustomerErrors.IdempotencyConflict,
                (await SendCommandAsync(provider, command with { Name = "Changed" }, ct)).Error);
            int calls = ((StoreRegistrationSqlTests.PricingStub)pricing).CoverageCalls;
            Result<CreateMyStoreResponse> replay = await SendCommandAsync(provider, command, ct);
            Assert.Equal(operation, replay.Value.StoreId);
            Assert.Equal(retry.Value.Coverage.ToArray(), replay.Value.Coverage.ToArray());
            Assert.Equal(calls, ((StoreRegistrationSqlTests.PricingStub)pricing).CoverageCalls);
            Assert.Equal(after, await SnapshotCustomersAsync(provider, ct));
        }, services => services.AddSingleton(pricing).AddSingleton<IPricingCoverageApi>(pricing).AddSingleton<IMyStorePostalInquiryStore>(inquiry)
            .AddDbContext<CustomersDbContext>(options => options.AddInterceptors(interruption)));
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
            Assert.Equal(items.Length, await context.Set<IdempotencyRecord>().CountAsync(row => row.ResultVersion == 2 && row.CompletedAtUtc.HasValue, ct));
            ImportCustomersResult replay = (await services.GetRequiredService<ISender>().Send(new ImportCustomersCommand(items.Reverse().ToArray()), ct)).Value;
            Assert.All(replay.Results, item => Assert.True(item.Succeeded, item.ErrorCode));
            Assert.Equal(items.Length, await context.Set<Customer>().CountAsync(ct));
            Assert.Equal(items.Length, await context.Set<IdempotencyRecord>().CountAsync(ct));
        });
    }

    [Fact]
    public async Task Inbox_consumer_and_jobs_use_the_module_write_connection_and_preserve_receipts()
    {
        Uri rabbit = GetOutageRabbit();
        await WithDatabaseAsync(async (provider, cancellationToken) =>
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(25));
            CancellationToken ct = timeout.Token;
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            IServiceProvider services = scope.ServiceProvider;
            CustomersDbContext context = services.GetRequiredService<CustomersDbContext>();
            IDbConnectionFactory writeFactory =
                services.GetRequiredKeyedService<IDbConnectionFactory>(typeof(CustomersWriteModule));
            await using DbConnection write = await writeFactory.OpenConnectionAsync(ct);
            Assert.Equal(context.Database.GetDbConnection().Database, write.Database);
            Assert.IsType<FailingReadConnectionFactory>(services.GetRequiredKeyedService<IDbConnectionFactory>(typeof(CustomersQueryModule)));

            var user = Guid.NewGuid();
            var registration = new CustomerMobileConfirmedIntegrationEvent(
                Guid.NewGuid(), DateTime.UtcNow, user, "First", "Last", "09120000000", "0000006839");
            using Microsoft.Extensions.Logging.ILoggerFactory logging = Microsoft.Extensions.Logging.LoggerFactory.Create(_ => { });
            using Microsoft.Extensions.Hosting.IHost host = CreateRegistrationReplayHost(
                context.Database.GetConnectionString()!, rabbit, logging, "write-route-" + user.ToString("N"));
            await host.StartAsync(ct);
            try
            {
                IBus bus = host.Services.GetRequiredService<IBus>();
                await bus.Publish(registration, send => send.MessageId = registration.Id, ct);
                await bus.Publish(registration, send => send.MessageId = registration.Id, ct);
                await WaitForRegistrationInboxAsync(context, registration.Id, ct);
                InboxMessage inbox = Assert.Single(await context.Set<InboxMessage>().AsNoTracking().ToListAsync(ct));
                Assert.NotNull(inbox.ProcessedOnUtc);
                Assert.Null(inbox.Error);
                Assert.Equal(user, Assert.Single(await context.Set<Customer>().AsNoTracking().ToListAsync(ct)).Id);

                var replayId = Guid.NewGuid();
                await bus.Publish(registration, send => send.MessageId = replayId, ct);
                await WaitUntilUnifiedAsync(async () => await context.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM customers.InboxMessages
                    WHERE EventId={registration.Id} AND MessageId={replayId} AND Status=3
                    """).SingleAsync(ct) == 1, ct);
                Assert.Equal(2, await context.Set<InboxMessage>().CountAsync(ct));
                Assert.Equal(user, Assert.Single(await context.Set<Customer>().AsNoTracking().ToListAsync(ct)).Id);
                Assert.Empty(await context.Set<OutboxMessage>().AsNoTracking().ToListAsync(ct));
            }
            finally
            {
                await host.StopAsync(CancellationToken.None);
            }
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
            ICustomerCommandRepository customers = services.GetRequiredService<ICustomerCommandRepository>();
            IBusinessIdempotencyStore<CustomersWriteModule> idempotency = services.GetRequiredService<IBusinessIdempotencyStore<CustomersWriteModule>>();
            ICustomersUnitOfWork unitOfWork = services.GetRequiredService<ICustomersUnitOfWork>();
            ITransactionExecutor<ICustomersUnitOfWork> executor =
                services.GetRequiredService<ITransactionExecutor<ICustomersUnitOfWork>>();
            var customerId = Guid.NewGuid();
            var operation = new BusinessIdempotencyRequest(
                new IdempotencyIdentity("test.atomic-receipt", "module", "test-atomic-receipt"), "test-fingerprint");
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(ct);

            async Task StageAsync(CancellationToken token)
            {
                BusinessIdempotencyResult reservation = await idempotency.ReserveAsync(operation, token);
                Assert.Equal(BusinessIdempotencyStatus.Reserved, reservation.Status);
                customers.Add(NewCustomer(customerId));
                idempotency.Complete(reservation, customerId, DateTime.UtcNow);
            }

            Result rejected = await executor.ExecuteAsync(unitOfWork, async token =>
            {
                await StageAsync(token);
                return Result.Failure(CustomerErrors.ConcurrencyConflict);
            }, TransactionIsolation.Serializable, ct);
            Assert.False(rejected.IsSuccess);
            Assert.Empty(context.ChangeTracker.Entries());

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => executor.ExecuteAsync(unitOfWork, async token =>
            {
                await StageAsync(token);
                await cancellation.CancelAsync();
                token.ThrowIfCancellationRequested();
                return Result.Success();
            }, TransactionIsolation.Serializable, cancellation.Token));
            Assert.Empty(context.ChangeTracker.Entries());
            Assert.Null(context.Database.CurrentTransaction);
            Assert.Equal(BusinessIdempotencyStatus.Available, (await idempotency.InspectAsync(operation, ct)).Status);
            Assert.False(await context.Set<Customer>().AnyAsync(ct));
            Assert.False(await context.Set<OutboxMessage>().AnyAsync(ct));

            Assert.True((await executor.ExecuteAsync(unitOfWork, async token =>
            {
                await StageAsync(token);
                return Result.Success();
            }, TransactionIsolation.Serializable, ct)).IsSuccess);
            Assert.Equal(customerId, (await idempotency.InspectAsync(operation, ct)).ResourceId);
            Assert.Single(await context.Set<Customer>().AsNoTracking().ToListAsync(ct));
            Assert.Empty(await context.Set<OutboxMessage>().AsNoTracking().ToListAsync(ct));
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
            ICountryCommandRepository countries = services.GetRequiredService<ICountryCommandRepository>();
            ICustomerCommandRepository customers = services.GetRequiredService<ICustomerCommandRepository>();
            Customer customer = NewCustomer(Guid.NewGuid());
            Store store = Store.Create(customer.Id, "Test store", "STORE", DateTime.UtcNow).Value;
            var country = Country.Create("Test country", "TST");

            countries.Add(country);
            customers.Add(customer);
            services.GetRequiredService<IStoreCommandRepository>().Add(store);
            await unitOfWork.SaveChangesAsync(ct);
            int countryId = country.Id;
            context.ChangeTracker.Clear();

            await using AsyncServiceScope staleScope = provider.CreateAsyncScope();
            ICountryCommandRepository staleCountries = staleScope.ServiceProvider.GetRequiredService<ICountryCommandRepository>();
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
            Assert.Single(await context.Set<IdempotencyRecord>().ToListAsync(ct));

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
            ICustomerCommandRepository repository = services.GetRequiredService<ICustomerCommandRepository>();
            ICustomersUnitOfWork unitOfWork = services.GetRequiredService<ICustomersUnitOfWork>();
            ICustomersBulkImportSession importSession = services.GetRequiredService<ICustomersBulkImportSession>();

            Assert.Same(unitOfWork, services.GetRequiredService<ICustomersUnitOfWork>());
            Assert.Same(context, services.GetRequiredService<CustomersDbContext>());
            Assert.Same(repository, services.GetRequiredService<ICustomerCommandRepository>());
            await using AsyncServiceScope other = provider.CreateAsyncScope();
            Assert.NotSame(context, other.ServiceProvider.GetRequiredService<CustomersDbContext>());
            Assert.NotSame(repository, other.ServiceProvider.GetRequiredService<ICustomerCommandRepository>());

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
        var registrationRace = new ConcurrentRegistrationTransactions();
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
            Assert.Empty(await context.Set<OutboxMessage>().AsNoTracking().ToListAsync(ct));
        }, services => services.AddDbContext<CustomersDbContext>(options => options.AddInterceptors(registrationRace)));
    }

    private static Customer NewCustomer(Guid id) =>
        Customer.Create(id, "Test customer", id.ToString("N"), "Test", "Customer", "", "", "", "", "", "", 0,
            "", "", null, DateTime.UtcNow).Value;

    private static async Task WithDatabaseAsync(
        Func<ServiceProvider, CancellationToken, Task> test,
        Action<IServiceCollection>? configure = null,
        bool useReadDatabase = false,
        Action<ConfigurationManager>? configureSettings = null,
        bool poolConnections = false,
        bool useDedicatedReadLogin = false, bool useMigrations = false)
    {
        string? database = Environment.GetEnvironmentVariable("ORDERPRO_READ_TEST_SQL");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(database), "Requires SQL Server with permission to create a disposable database.");
        CancellationToken ct = TestContext.Current.CancellationToken;
        var settings = new SqlConnectionStringBuilder(database)
        {
            InitialCatalog = "OrderProCommandTest_" + Guid.NewGuid().ToString("N"),
            Pooling = poolConnections
        };
        string readConnection = CustomersSqlFixture.ReadConnectionString(settings.InitialCatalog);
        if (useDedicatedReadLogin)
        {
            string? readLogin = Environment.GetEnvironmentVariable("ORDERPRO_CUSTOMERS_TEST_READ_LOGIN_SQL");
            Assert.SkipWhen(string.IsNullOrWhiteSpace(readLogin), "Requires the dedicated SQL test login.");
            var read = new SqlConnectionStringBuilder(readLogin) { InitialCatalog = settings.InitialCatalog, Pooling = false };
            Assert.Equal(settings.DataSource, read.DataSource);
            Assert.Equal("orderpro_cust12e_query", read.UserID);
            readConnection = read.ConnectionString;
        }
        using var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:ReadDatabase"] = readConnection,
            ["ConnectionStrings:WriteDatabase"] = settings.ConnectionString
        };
        configureSettings?.Invoke(configuration);

        IServiceCollection services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<InsertOutboxMessagesInterceptor>()
            .AddSingleton<IDateTimeProvider, TestClock>()
            .AddApplication([System.Reflection.Assembly.Load("OrderPro.Modules.Customers.Application")])
            .AddCustomersModule(configuration);
        if (!useDedicatedReadLogin)
        {
            services.AddKeyedScoped<IDbConnectionFactory>(typeof(CustomersQueryModule), (_, _) => useReadDatabase
                ? new DbConnectionFactory(settings.ConnectionString) : new FailingReadConnectionFactory());
        }
        configure?.Invoke(services);
        await using ServiceProvider provider = services.BuildServiceProvider();

        await using AsyncServiceScope owner = provider.CreateAsyncScope();
        CustomersDbContext context = owner.ServiceProvider.GetRequiredService<CustomersDbContext>();
        try
        {
            if (useMigrations)
            {
                await context.Database.MigrateAsync(ct);
            }
            else
            {
                await context.Database.EnsureCreatedAsync(ct);
            }
            if (useDedicatedReadLogin)
            {
                await context.Database.ExecuteSqlRawAsync("""
                    CREATE USER [orderpro_cust12e_query] FOR LOGIN [orderpro_cust12e_query];
                    GRANT SELECT ON SCHEMA::[customers] TO [orderpro_cust12e_query];
                    """, ct);
            }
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

    private sealed class ConcurrentRegistrationTransactions : DbTransactionInterceptor
    {
        private readonly TaskCompletionSource bothStarting = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int attempts;

        public override async ValueTask<InterceptionResult<DbTransaction>> TransactionStartingAsync(
            DbConnection connection, TransactionStartingEventData eventData, InterceptionResult<DbTransaction> result,
            CancellationToken cancellationToken = default)
        {
            if (eventData.IsolationLevel == System.Data.IsolationLevel.Serializable)
            {
                if (Interlocked.Increment(ref attempts) == 2)
                {
                    bothStarting.TrySetResult();
                }

                await bothStarting.Task.WaitAsync(TimeSpan.FromSeconds(15), cancellationToken);
            }

            return result;
        }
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
        public int ReadCount => Volatile.Read(ref readers);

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

}
