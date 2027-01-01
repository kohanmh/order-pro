using System.Data;
using OrderPro.Modules.Pricing.Application.Quotes.Queries.Shared;
using System.Data.Common;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.FieldSales.PublicApi;
using OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveProductOffers;
using OrderPro.Modules.Pricing.Application.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Pricing.IntegrationTests.Quotes;

public sealed class VisitorPricingScopeTests
{
    [Fact]
    public async Task Visitor_subject_applies_product_limits_and_system_or_customer_callers_do_not()
    {
        var productId = Guid.NewGuid();
        var subjectId = Guid.NewGuid();
        var customerUserId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var storeId = Guid.NewGuid();
        var allowedProductId = Guid.NewGuid();
        RecordingFieldSales fieldSales = new(subjectId, allowedProductId);
        RecordingCustomers customers = new();
        using QuietConnectionFactory connections = new();
        using ServiceProvider queryServices = PricingQueryTestServices.Create(connections);
        using ServiceProvider services = new ServiceCollection()
            .AddSingleton<IRequestHandler<ResolveProductOffersQuery, Result<ResolvedProductOffersResponse>>>(
                new ResolveProductOffersQueryHandler(
                    queryServices.GetRequiredService<IQuoteQueryRepository>(),
                    customers,
                    customers,
                    new EmptyCatalog(),
                    fieldSales,
                    new FixedClock()))
            .BuildServiceProvider();
        var api = new PricingApi(new Mediator(services), NullLogger<PricingApi>.Instance);
        PricingProductOfferLine[] lines = [new(productId, 1)];

        Result<IReadOnlyList<PricingResolvedProductOffer>> visitor = await api.ResolveProductOffersAsync(
            customerId,
            storeId,
            lines,
            "token",
            subjectId,
            isVisitorSession: true,
            TestContext.Current.CancellationToken);

        Assert.True(visitor.IsSuccess);
        Assert.Equal("visitor_product_access_denied", visitor.Value[0].SkipReason);
        Assert.Equal([subjectId], fieldSales.Subjects);
        Assert.Equal([(subjectId, true)], customers.OrderableCalls);
        Assert.Equal(0, customers.StoreBranchCalls);
        Assert.Equal(0, connections.Commands);

        int salesCalls = fieldSales.Subjects.Count;
        int orderableCalls = customers.OrderableCalls.Count;
        Result<IReadOnlyList<PricingResolvedProductOffer>> system = await api.ResolveProductOffersAsync(
            customerId,
            storeId,
            lines,
            "token",
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(system.IsSuccess);
        Assert.Equal("product_owner_missing", system.Value[0].SkipReason);
        Assert.Equal(salesCalls, fieldSales.Subjects.Count);
        Assert.Equal(orderableCalls, customers.OrderableCalls.Count);
        Assert.Equal(Guid.Empty, customers.LastScopeUserId);
        Assert.Equal(1, customers.StoreBranchCalls);
        Assert.Equal(0, connections.Commands);

        Result<IReadOnlyList<PricingResolvedProductOffer>> customer = await api.ResolveProductOffersAsync(
            customerId,
            storeId,
            lines,
            "token",
            customerUserId,
            isVisitorSession: false,
            TestContext.Current.CancellationToken);

        Assert.True(customer.IsSuccess);
        Assert.Equal("product_owner_missing", customer.Value[0].SkipReason);
        Assert.Equal(salesCalls, fieldSales.Subjects.Count);
        Assert.Equal((customerUserId, false), customers.OrderableCalls[^1]);
        Assert.Equal(1, customers.StoreBranchCalls);
        Assert.Equal(0, connections.Commands);
    }

    private sealed class RecordingFieldSales(Guid expectedSubjectId, Guid allowedProductId) : IFieldSalesApi
    {
        public List<Guid> Subjects { get; } = [];

        public Task<FieldSalesVisitorScopeLookup> GetVisitorSalesScopeAsync(
            Guid subjectId,
            CancellationToken cancellationToken = default)
        {
            Subjects.Add(subjectId);
            if (subjectId != expectedSubjectId)
            {
                return Task.FromResult(new FieldSalesVisitorScopeLookup(
                    FieldSalesVisitorScopeStatus.Unavailable, null));
            }

            return Task.FromResult(new FieldSalesVisitorScopeLookup(
                FieldSalesVisitorScopeStatus.Available,
                new FieldSalesVisitorScope(
                    true,
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    new HashSet<Guid> { allowedProductId })));
        }
    }

    private sealed class RecordingCustomers : ICustomerStoreAccessApi, ICustomerDirectoryApi
    {
        Task<bool> ICustomerStoreAccessApi.CanAccessStoreOrderHistoryAsync(
            Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) =>
            Task.FromResult(false);

        Task<Result<IReadOnlyList<Guid>>> ICustomerStoreAccessApi.GetOrderableVendorBranchIdsAsync(
            Guid userId,
            Guid customerId,
            Guid storeId,
            bool delegated,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Failure<IReadOnlyList<Guid>>(
                Error.Problem("Customers.OrderableBranchesUnavailable", "Orderable branches are not available.")));

        Task<VendorBranchAccessRequestStatus?> ICustomerStoreAccessApi.GetLatestVendorBranchAccessRequestStatusAsync(
            Guid storeId,
            Guid customerId,
            Guid vendorId,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<bool> ICustomerStoreAccessApi.CanAccessFinancialScopeAsync(
            Guid userId,
            Guid customerId,
            CancellationToken cancellationToken) =>
            Task.FromResult(false);

        Task<CustomerDiscountAudienceLookup> ICustomerStoreAccessApi.GetDiscountAudienceAsync(
            Guid userId,
            Guid customerId,
            Guid? storeId,
            bool delegated,
            CancellationToken cancellationToken) =>
            Task.FromResult(new CustomerDiscountAudienceLookup(false, null));

        Task<Result<bool>> ICustomerStoreAccessApi.CheckStoreAccessAsync(
            Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result<bool>> ICustomerStoreAccessApi.ValidateActiveResourceScopeAsync(
            Guid customerId, Guid? storeId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result<CustomerStorefrontAudience>> ICustomerStoreAccessApi.GetStorefrontAudienceForUserAsync(
            Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result<CustomerDiscountCategories>> ICustomerStoreAccessApi.GetDiscountCategoriesAsync(
            Guid userId, Guid customerId, Guid? storeId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result<VendorBranchAccessRequestStatus?>> ICustomerStoreAccessApi.LookupVendorBranchAccessRequestStatusAsync(
            Guid storeId, Guid customerId, Guid vendorId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result> ICustomerDirectoryApi.EnsureRegisteredCustomerAsync(
            Guid userId,
            string firstName,
            string lastName,
            string mobile,
            string nationalCode,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Failure(
                Error.Problem("Customers.RegistrationUnavailable", "Customer registration is not available.")));

        Task<IReadOnlyList<Guid>> ICustomerDirectoryApi.GetAssignedVendorIdsForStoreAsync(
            Guid storeId,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);

        Task<IReadOnlyDictionary<Guid, string>> ICustomerDirectoryApi.GetStoreNamesAsync(
            IReadOnlyList<Guid> storeIds,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());

        Task<IReadOnlyList<Guid>> ICustomerDirectoryApi.FindNearbyActiveStoreIdsAsync(
            Guid originStoreId,
            double radiusKilometers,
            int maxCandidates,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);

        Task<Result<IReadOnlyDictionary<Guid, string>>> ICustomerDirectoryApi.LookupCustomerNamesAsync(
            IReadOnlyList<Guid> customerIds, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result<IReadOnlyDictionary<Guid, string>>> ICustomerDirectoryApi.LookupStoreNamesAsync(
            IReadOnlyList<Guid> storeIds, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result<IReadOnlyList<Guid>>> ICustomerDirectoryApi.LookupStoreVendorBranchIdsAsync(
            Guid storeId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public List<(Guid UserId, bool Delegated)> OrderableCalls { get; } = [];

        public Guid? LastScopeUserId { get; private set; }

        public int StoreBranchCalls { get; private set; }

        public Task<Result<IReadOnlyList<CustomerOrderableBranch>>> GetOrderableBranchesAsync(
            Guid userId,
            Guid customerId,
            Guid storeId,
            bool delegated = false,
            CancellationToken cancellationToken = default)
        {
            OrderableCalls.Add((userId, delegated));
            return Task.FromResult(Result.Success<IReadOnlyList<CustomerOrderableBranch>>([]));
        }

        public Task<Result> EnsurePricingScopeAsync(
            Guid? customerId,
            Guid? storeId,
            Guid userId = default,
            CancellationToken cancellationToken = default)
        {
            LastScopeUserId = userId;
            return Task.FromResult(Result.Success());
        }

        public Task<IReadOnlyList<Guid>> GetStoreVendorBranchIdsAsync(
            Guid storeId,
            CancellationToken cancellationToken = default)
        {
            StoreBranchCalls++;
            return Task.FromResult<IReadOnlyList<Guid>>([]);
        }

        public Task<Result<IReadOnlyList<CustomerStoreVendorBranch>>> GetStoreVendorBranchesAsync(
            Guid storeId,
            CancellationToken cancellationToken = default)
        {
            StoreBranchCalls++;
            return Task.FromResult(Result.Success<IReadOnlyList<CustomerStoreVendorBranch>>([]));
        }




        public Task<bool> IsVendorAssignedToStoreAsync(
            Guid storeId,
            Guid vendorId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> IsStoreAccessibleAsync(
            Guid userId,
            Guid customerId,
            Guid storeId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<CustomerStorefrontAudienceLookup> GetStorefrontAudienceAsync(
            Guid userId,
            Guid customerId,
            Guid storeId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Guid>> GetAssignedCustomerCategoryIdsAsync(
            Guid customerId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Guid>> GetAssignedStoreCategoryIdsAsync(
            Guid storeId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(
            IReadOnlyList<Guid> customerIds,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyDictionary<Guid, string>> GetCustomerCategoryNamesAsync(
            IReadOnlyList<Guid> customerCategoryIds,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyDictionary<Guid, string>> GetStoreCategoryNamesAsync(
            IReadOnlyList<Guid> storeCategoryIds,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class EmptyCatalog : ICatalogQueryApi, ICatalogImportApi
    {
        public Task<IReadOnlyList<CatalogProductLookupItem>> LookupProductsAsync(
            IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CatalogProductLookupItem>>([]);

        public Task<Result<CatalogProductDiscountFacts>> GetProductDiscountFactsAsync(
            Guid productId,
            Guid customerId,
            Guid storeId,
            Guid userId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();




    
        public Task<ImportCatalogBrandsResponse> ImportBrandsAsync(
            ImportCatalogBrandsRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<ImportCatalogCategoriesResponse> ImportCategoriesAsync(
            ImportCatalogCategoriesRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<ImportCatalogProductCategoriesResponse> ImportProductCategoriesAsync(
            ImportCatalogProductCategoriesRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<ImportCatalogProductsResponse> ImportProductsAsync(
            ImportCatalogProductsRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class QuietConnectionFactory : IDbConnectionFactory, IDisposable
    {
        private readonly QuietConnection _connection = new();

        public int Commands => _connection.Commands;

        public ValueTask<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default) =>
            ValueTask.FromResult<DbConnection>(_connection);

        public void Dispose() => _connection.Dispose();

        private sealed class QuietConnection : DbConnection
        {
            public int Commands { get; private set; }

            private int _lifecycle;

#nullable disable
            public override string ConnectionString { get; set; } = string.Empty;
#nullable restore

            public override string Database => string.Empty;

            public override string DataSource => string.Empty;

            public override string ServerVersion => _lifecycle.ToString(System.Globalization.CultureInfo.InvariantCulture);

            public override ConnectionState State => ConnectionState.Open;

            public override void ChangeDatabase(string databaseName) => _lifecycle += databaseName.Length;

            public override void Close() => _lifecycle++;

            public override void Open() => _lifecycle++;

            protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) =>
                throw new InvalidOperationException("pricing-sql");

            protected override DbCommand CreateDbCommand()
            {
                Commands++;
                throw new InvalidOperationException("pricing-sql");
            }
        }
    }

    private sealed class FixedClock : IDateTimeProvider
    {
        public DateTime UtcNow => new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        public DateTime Now => UtcNow;
    }
}
