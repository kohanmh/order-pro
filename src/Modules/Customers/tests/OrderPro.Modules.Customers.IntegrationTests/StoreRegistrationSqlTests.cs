using Microsoft.Data.SqlClient;
using OrderPro.Modules.Customers.Infrastructure.Database.Commands;
using System.Data;
using System.Data.Common;
using System.Reflection;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetMyStores;
using OrderPro.Modules.Customers.Application.Stores.Commands.PostalInquiry;
using OrderPro.Modules.Customers.Application.Stores.Commands.CreateMyStore;
using OrderPro.Modules.Customers.Application.Stores.Commands.DeactivateMyStore;
using OrderPro.Modules.Customers.Domain.Countries;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMemberships;
using OrderPro.Modules.Customers.Domain.Provinces;
using OrderPro.Modules.Customers.Domain.Provinces.Cities;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreVendorBranches;
using OrderPro.Modules.Customers.Bootstrapper;
using OrderPro.Modules.Customers.Infrastructure;
using OrderPro.Modules.Customers.Infrastructure.Database;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed class StoreRegistrationSqlTests
{
    [Fact]
    public async Task Store_registration_persists_only_unique_matches_and_reads_current_links()
    {
        string? database = Environment.GetEnvironmentVariable("ORDERPRO_COVERAGE_QA_SQL");
        Assert.SkipWhen(string.IsNullOrEmpty(database), "Requires a migrated SQL Server test database.");
        CancellationToken ct = TestContext.Current.CancellationToken;
        using var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:ReadDatabase"] = CustomersSqlFixture.ReadConnectionString(new SqlConnectionStringBuilder(database).InitialCatalog),
            ["ConnectionStrings:WriteDatabase"] = database
        };
        IPricingQueryApi pricing = DispatchProxy.Create<IPricingQueryApi, PricingStub>();
        var readConnections = new RecordingReadConnectionFactory(database);
        ((PricingStub)pricing).OnBranchLookup = () =>
        {
            Assert.NotEmpty(readConnections.Opened);
            Assert.All(readConnections.Opened, connection => Assert.Equal(ConnectionState.Closed, connection.State));
        };
        var verificationId = Guid.NewGuid();
        var inquiryStore = new TestMyStorePostalInquiryStore();
        await using ServiceProvider services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IConfiguration>(configuration)
            .AddSingleton(pricing)
            .AddSingleton<IPricingCoverageApi>((PricingStub)pricing)
            .AddSingleton<IPricingVendorDirectoryApi>((PricingStub)pricing)
            .AddSingleton<InsertOutboxMessagesInterceptor>()
            .AddSingleton<IDateTimeProvider, TestClock>()
            .AddApplication([System.Reflection.Assembly.Load("OrderPro.Modules.Customers.Application")])
            .AddCustomersModule(configuration)
            .AddKeyedScoped<IDbConnectionFactory>(typeof(CustomersQueryModule), (_, _) => readConnections)
            .AddSingleton<IMyStorePostalInquiryStore>(inquiryStore)
            .BuildServiceProvider();
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();
        CustomersDbContext context = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();

        string code = Guid.NewGuid().ToString("N");
        Customer customer = Customer.Create("Store QA", code, "", "", "", "", "", "", "", "", 0, "", "", null, DateTime.UtcNow).Value;
        Customer otherCustomer = Customer.Create("Other store QA", Guid.NewGuid().ToString("N"),
            "", "", "", "", "", "", "", "", 0, "", "", null, DateTime.UtcNow).Value;
        var user = Guid.NewGuid();
        var operation = Guid.NewGuid();
        var rejectedOperation = Guid.NewGuid();
        var country = Country.Create("Coverage QA", code[..3]);
        context.AddRange(customer, CustomerMembership.Create(user, customer.Id),
            otherCustomer, CustomerMembership.Create(user, otherCustomer.Id), country);
        await new CustomersUnitOfWork(context).SaveChangesAsync(ct);
        var province = Province.Create(country.Id, "Province QA", code[..3]);
        context.Add(province);
        await new CustomersUnitOfWork(context).SaveChangesAsync(ct);
        var city = City.Create(province.Id, "City QA");
        context.Add(city);
        await new CustomersUnitOfWork(context).SaveChangesAsync(ct);

        try
        {
            inquiryStore.Set(new MyStorePostalInquiryRecord(
                verificationId,
                customer.Id,
                user,
                "1234567890",
                "Address",
                35.5m,
                51.5m,
                city.Id,
                province.Name,
                city.Name,
                DateTime.UtcNow.AddHours(1)));

            var command = new CreateMyStoreCommand(
                user,
                customer.Id,
                operation,
                "QA store",
                "1234567890",
                null,
                null,
                null,
                verificationId);
            Result<CreateMyStoreResponse> created = await sender.Send(command, ct);
            Assert.True(created.IsSuccess, created.Error.Code);
            Assert.Equal(3, created.Value.Coverage.Count);
            Guid branchId = Assert.Single(created.Value.Coverage, item => item.CandidateCount == 1).BranchId!.Value;

            ((PricingStub)pricing).DuplicateMatchForVendor = true;
            Result<CreateMyStoreResponse> replay = await sender.Send(command, ct);
            Assert.True(replay.IsSuccess, replay.Error.Code);
            Assert.Equal(operation, replay.Value.StoreId);
            Assert.Equal(branchId, Assert.Single(replay.Value.Coverage, item => item.CandidateCount == 1).BranchId);
            Assert.Equal(created.Value.Coverage.ToArray(), replay.Value.Coverage.ToArray());
            Assert.Equal(1, inquiryStore.ReadCount);
            Assert.Equal(1, ((PricingStub)pricing).CoverageCalls);

            Result<CreateMyStoreResponse> changed = await sender.Send(command with { Name = "Different store" }, ct);
            Assert.Equal(CustomerErrors.IdempotencyConflict, changed.Error);
            var otherMember = Guid.NewGuid();
            context.Add(CustomerMembership.Create(otherMember, customer.Id));
            await new CustomersUnitOfWork(context).SaveChangesAsync(ct);
            Result<CreateMyStoreResponse> wrongActor = await sender.Send(command with { UserId = otherMember }, ct);
            Assert.Equal(CustomerErrors.IdempotencyConflict, wrongActor.Error);
            Result<CreateMyStoreResponse> wrongCustomer = await sender.Send(command with { CustomerId = otherCustomer.Id }, ct);
            Assert.Equal(CustomerErrors.IdempotencyConflict, wrongCustomer.Error);
            Result<CreateMyStoreResponse> nonMember = await sender.Send(command with { UserId = Guid.NewGuid() }, ct);
            Assert.Equal(StoreErrors.CustomerNotFound, nonMember.Error);
            Assert.Equal(1, inquiryStore.ReadCount);
            Assert.Equal(1, ((PricingStub)pricing).CoverageCalls);

            Assert.Null(await inquiryStore.GetAsync(verificationId, ct));
            Result<CreateMyStoreResponse> replayAfterRemoval = await sender.Send(command, ct);
            Assert.True(replayAfterRemoval.IsSuccess, replayAfterRemoval.Error.Code);
            Assert.Equal(operation, replayAfterRemoval.Value.StoreId);
            Result<CreateMyStoreResponse> differentData = await sender.Send(command with { Name = "QA store changed" }, ct);
            Assert.True(differentData.IsFailure);
            Assert.Equal(CustomerErrors.IdempotencyConflict, differentData.Error);
            Result<CreateMyStoreResponse> unknownCustomer = await sender.Send(
                command with { CustomerId = Guid.NewGuid() },
                ct);
            Assert.True(unknownCustomer.IsFailure);
            Assert.Equal(1, await context.Set<Store>().CountAsync(row => row.Id == operation, ct));
            Assert.Equal(1, await context.Set<StoreVendorBranch>().CountAsync(row => row.StoreId == operation, ct));
            StoreVendorBranch mapping = Assert.Single(await context.Set<StoreVendorBranch>()
                .Where(row => row.StoreId == operation).ToListAsync(ct));
            Assert.Equal(branchId, mapping.VendorBranchId);

            Assert.True((await sender.Send(new DeactivateMyStoreCommand(Guid.NewGuid(), customer.Id, operation), ct)).IsFailure);
            Assert.True((await sender.Send(new CreateMyStoreCommand(
                Guid.NewGuid(),
                customer.Id,
                Guid.NewGuid(),
                "QA store",
                "1234567890",
                null,
                null,
                null,
                verificationId), ct)).IsFailure);
            Assert.True((await sender.Send(new DeactivateMyStoreCommand(user, customer.Id, operation), ct)).IsSuccess);
            Assert.True((await sender.Send(new DeactivateMyStoreCommand(user, customer.Id, operation), ct)).IsSuccess);
            MyStoreResponse store = Assert.Single((await sender.Send(new GetMyStoresQuery(user, customer.Id), ct)).Value);
            Assert.False(store.IsActive);
            ICustomerStoreAccessApi customers = scope.ServiceProvider.GetRequiredService<ICustomerStoreAccessApi>();
            Assert.True(await customers.CanAccessStoreOrderHistoryAsync(user, customer.Id, operation, ct));
            Assert.False(await customers.CanAccessStoreOrderHistoryAsync(Guid.NewGuid(), customer.Id, operation, ct));
            Assert.True((await customers.GetOrderableVendorBranchIdsAsync(user, customer.Id, operation, cancellationToken: ct)).IsFailure);
            Assert.Equal(branchId, Assert.Single(store.CurrentBranches).Id);

            Result<CreateMyStoreResponse> rejected = await sender.Send(command with { OperationId = rejectedOperation }, ct);
            Assert.Equal(CustomerErrors.IdempotencyConflict, rejected.Error);
            Assert.False(await context.Set<Store>().AnyAsync(row => row.Id == rejectedOperation, ct));
            Assert.False(await context.Set<StoreVendorBranch>().AnyAsync(row => row.StoreId == rejectedOperation, ct));

            int postalCalls = inquiryStore.ReadCount;
            int pricingCalls = ((PricingStub)pricing).CoverageCalls;
            await context.Set<CustomerMembership>().Where(row => row.UserId == user && row.CustomerId == customer.Id)
                .ExecuteDeleteAsync(ct);
            context.ChangeTracker.Clear();
            Result<CreateMyStoreResponse> revokedReplay = await sender.Send(command, ct);
            Assert.Equal(StoreErrors.CustomerNotFound, revokedReplay.Error);
            Assert.Equal(postalCalls, inquiryStore.ReadCount);
            Assert.Equal(pricingCalls, ((PricingStub)pricing).CoverageCalls);
        }
        finally
        {
            await context.Set<IdempotencyRecord>().Where(row =>
                (row.OperationName == "customers.create-my-store" && (row.ResourceId == operation || row.ResourceId == rejectedOperation))
                || (row.OperationName == "customers.consume-store-verification" && row.IdempotencyKey == verificationId.ToString("D")))
                .ExecuteDeleteAsync(ct);
            await context.Set<StoreVendorBranch>().Where(row => row.StoreId == operation || row.StoreId == rejectedOperation).ExecuteDeleteAsync(ct);
            await context.Set<Store>().Where(row => row.Id == operation || row.Id == rejectedOperation).ExecuteDeleteAsync(ct);
            await context.Set<CustomerMembership>().Where(row => row.CustomerId == customer.Id || row.CustomerId == otherCustomer.Id)
                .ExecuteDeleteAsync(ct);
            await context.Set<Customer>().Where(row => row.Id == customer.Id || row.Id == otherCustomer.Id).ExecuteDeleteAsync(ct);
            await context.Set<City>().Where(row => row.Id == city.Id).ExecuteDeleteAsync(ct);
            await context.Set<Province>().Where(row => row.Id == province.Id).ExecuteDeleteAsync(ct);
            await context.Set<Country>().Where(row => row.Id == country.Id).ExecuteDeleteAsync(ct);
        }
    }

    private sealed class RecordingReadConnectionFactory(string connectionString) : IDbConnectionFactory
    {
        public List<DbConnection> Opened { get; } = [];

        public async ValueTask<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
        {
            DbConnection connection = await new DbConnectionFactory(connectionString).OpenConnectionAsync(cancellationToken);
            Opened.Add(connection);
            return connection;
        }
    }

    internal sealed class TestMyStorePostalInquiryStore : IMyStorePostalInquiryStore
    {
        private MyStorePostalInquiryRecord? _record;
        public int ReadCount { get; private set; }

        public void Set(MyStorePostalInquiryRecord record) => _record = record;

        public Task<MyStorePostalInquiryRecord?> GetAsync(Guid verificationId, CancellationToken cancellationToken = default)
        {
            ReadCount++;
            return Task.FromResult(_record is not null && _record.VerificationId == verificationId ? _record : null);
        }

        public Task RemoveAsync(Guid verificationId, CancellationToken cancellationToken = default)
        {
            if (_record?.VerificationId == verificationId)
            {
                _record = null;
            }

            return Task.CompletedTask;
        }

        public Task SaveAsync(MyStorePostalInquiryRecord record, TimeSpan ttl, CancellationToken cancellationToken = default)
        {
            _record = record;
            return Task.CompletedTask;
        }
    }

    private sealed class TestClock : IDateTimeProvider
    {
        public DateTime Now => UtcNow;
        public DateTime UtcNow => DateTime.UtcNow;
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1852", Justification = "DispatchProxy generates the derived type at runtime.")]
    internal class PricingStub : DispatchProxy, IPricingVendorDirectoryApi, IPricingCoverageApi
    {
        public PricingVendorBranchLookup Branch { get; set; } =
            new(Guid.NewGuid(), "Branch", "B01", Guid.NewGuid(), "Vendor", true);
        private int coverageCalls;

        public Action? OnBranchLookup { get; set; }
        public bool DuplicateMatchForVendor { get; set; }
        public IReadOnlyList<VendorLookup> Vendors { get; set; } = [];
        public Func<CancellationToken, Task>? OnVendorLookup { get; set; }
        public int CoverageCalls => Volatile.Read(ref coverageCalls);

        Task<IReadOnlyList<VendorLookup>> IPricingVendorDirectoryApi.GetVendorsAsync(CancellationToken cancellationToken) =>
            GetVendorsAsync(cancellationToken);

        Task<IReadOnlyList<PricingVendorBranchLookup>> IPricingVendorDirectoryApi.LookupVendorBranchesAsync(
            IReadOnlyCollection<Guid> vendorBranchIds, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return vendorBranchIds.Contains(Branch.Id)
                ? LookupBranches()
                : Task.FromResult<IReadOnlyList<PricingVendorBranchLookup>>([]);
        }

        Task<Result<IReadOnlyList<PricingCoverageMatch>>> IPricingCoverageApi.MatchCoverageAsync(
            decimal longitude, decimal latitude, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(Result.Success(Matches()));
        }

        Task<Result<IReadOnlyList<PricingVendorBranchName>>> IPricingVendorDirectoryApi.LookupVendorsAsync(
            IReadOnlyCollection<Guid> vendorIds, CancellationToken cancellationToken) =>
            LookupDirectoryVendorsAsync(vendorIds, cancellationToken);

        Task<Result<IReadOnlyList<PricingActiveVendor>>> IPricingVendorDirectoryApi.ListActiveVendorsAsync(CancellationToken cancellationToken) =>
            ListDirectoryVendorsAsync(cancellationToken);

        private Task<Result<IReadOnlyList<PricingVendorBranchName>>> LookupDirectoryVendorsAsync(
            IReadOnlyCollection<Guid> vendorIds, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(Result.Success<IReadOnlyList<PricingVendorBranchName>>(
                vendorIds.Contains(Branch.VendorId) ? [new(Branch.VendorId, Branch.VendorName, Branch.Id, Branch.Name)] : []));
        }

        private Task<Result<IReadOnlyList<PricingActiveVendor>>> ListDirectoryVendorsAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(Result.Success<IReadOnlyList<PricingActiveVendor>>(
                [new(Branch.VendorId, Branch.VendorName, null), .. Vendors.Where(v => v.IsActive).Select(v => new PricingActiveVendor(v.Id, v.Name, null))]));
        }

        protected override object Invoke(MethodInfo? targetMethod, object?[]? args) =>
            targetMethod?.Name switch
            {
                nameof(IPricingQueryApi.LookupVendorsAsync) => LookupDirectoryVendorsAsync((IReadOnlyCollection<Guid>)args![0]!),
                nameof(IPricingQueryApi.ListActiveVendorsAsync) => ListDirectoryVendorsAsync(),
                nameof(IPricingQueryApi.SearchVendorBranchIdsAsync) => Task.FromResult<IReadOnlyList<Guid>>([Branch.Id]),
                nameof(IPricingQueryApi.LookupVendorBranchesAsync) => LookupBranches(),
                nameof(IPricingQueryApi.GetVendorsAsync) => GetVendorsAsync((CancellationToken)args![0]!),
                nameof(IPricingQueryApi.MatchCoverageAsync) => Task.FromResult(Result.Success(Matches())),
                _ => throw new NotSupportedException(targetMethod?.Name)
            };

        private async Task<IReadOnlyList<VendorLookup>> GetVendorsAsync(CancellationToken ct)
        {
            if (OnVendorLookup is not null)
            {
                await OnVendorLookup(ct);
            }

            return Vendors;
        }

        private Task<IReadOnlyList<PricingVendorBranchLookup>> LookupBranches()
        {
            OnBranchLookup?.Invoke();
            return Task.FromResult<IReadOnlyList<PricingVendorBranchLookup>>([Branch]);
        }

        private IReadOnlyList<PricingCoverageMatch> Matches()
        {
            Interlocked.Increment(ref coverageCalls);
            PricingCoverageMatch selected = new(Branch.VendorId, Branch.VendorName, 1, Branch.Id, Branch.Name);
            return DuplicateMatchForVendor
                ? [selected, selected with { BranchId = Guid.NewGuid() }]
                : [selected, new(Guid.NewGuid(), "Outside", 0, null, null), new(Guid.NewGuid(), "Boundary", 2, null, null)];
        }
    }
}
