using System.Data;
using System.Data.Common;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.FieldSales.PublicApi;
using OrderPro.Modules.Pricing.Application.Quotes.Queries.GetVendorListPrices;

namespace OrderPro.Modules.Pricing.IntegrationTests.Quotes;

public sealed class VisitorOfferDenialTests
{
    private static readonly Guid SubjectId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid VisitorBranch = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid OtherBranch = Guid.Parse("55555555-5555-5555-5555-555555555555");
    private static readonly Guid AllowedProduct = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid DeniedProduct = Guid.Parse("44444444-4444-4444-4444-444444444444");
    private static readonly Guid CustomerId = Guid.Parse("66666666-6666-6666-6666-666666666666");
    private static readonly Guid StoreId = Guid.Parse("77777777-7777-7777-7777-777777777777");
    private static readonly Guid VendorId = Guid.Parse("88888888-8888-8888-8888-888888888888");
    private static readonly Guid VendorProductId = Guid.Parse("99999999-9999-9999-9999-999999999999");

    [Fact]
    public async Task Visitor_session_denies_product_that_empty_user_system_path_still_prices()
    {
        SelectedVendorListPriceOffer offer = Offer(DeniedProduct, VisitorBranch);
        FakeFieldSales visitorSales = RestrictedScope();
        using ProbeConnectionFactory visitorDb = new();
        Result<IReadOnlyList<VendorListPriceResponse>> visitor = await Handler(visitorDb, visitorSales).Handle(
            Query(isVisitorSession: true, SubjectId, offer),
            TestContext.Current.CancellationToken);

        Assert.True(visitor.IsSuccess);
        Assert.Empty(visitor.Value);
        Assert.Equal(1, visitorSales.Calls);
        Assert.Equal(0, visitorDb.Opens);

        FakeFieldSales systemSales = RestrictedScope();
        using ProbeConnectionFactory systemDb = new();
        InvalidOperationException system = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Handler(systemDb, systemSales).Handle(
                Query(isVisitorSession: false, Guid.Empty, offer),
                TestContext.Current.CancellationToken));

        Assert.Equal(ProbeConnection.PricingSql, system.Message);
        Assert.Equal(0, systemSales.Calls);
        Assert.Equal(1, systemDb.Opens);
        Assert.Equal(1, systemDb.Commands);
    }

    [Fact]
    public async Task Visitor_session_denies_branch_that_empty_user_system_path_still_prices()
    {
        SelectedVendorListPriceOffer offer = Offer(AllowedProduct, OtherBranch);
        FakeFieldSales visitorSales = RestrictedScope();
        using ProbeConnectionFactory visitorDb = new();
        Result<IReadOnlyList<VendorListPriceResponse>> visitor = await Handler(visitorDb, visitorSales).Handle(
            Query(isVisitorSession: true, SubjectId, offer),
            TestContext.Current.CancellationToken);

        Assert.True(visitor.IsSuccess);
        Assert.Empty(visitor.Value);
        Assert.Equal(1, visitorSales.Calls);
        Assert.Equal(1, visitorDb.Opens);
        Assert.Equal(0, visitorDb.Commands);

        FakeFieldSales systemSales = RestrictedScope();
        using ProbeConnectionFactory systemDb = new();
        InvalidOperationException system = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Handler(systemDb, systemSales).Handle(
                Query(isVisitorSession: false, Guid.Empty, offer),
                TestContext.Current.CancellationToken));

        Assert.Equal(ProbeConnection.PricingSql, system.Message);
        Assert.Equal(0, systemSales.Calls);
        Assert.Equal(1, systemDb.Commands);
    }

    private static GetVendorListPricesQueryHandler Handler(
        ProbeConnectionFactory connections,
        FakeFieldSales fieldSales) =>
        new(connections, new FixedClock(), new UnusedCustomerApi(), fieldSales);

    private static GetVendorListPricesQuery Query(
        bool isVisitorSession,
        Guid userId,
        SelectedVendorListPriceOffer offer) =>
        new(
            [new VendorListPriceItem(offer.ProductId, offer.Quantity)],
            VendorId: null,
            CustomerId,
            StoreId,
            IsVisitorSession: isVisitorSession,
            UserId: userId,
            SelectedOffers: [offer]);

    private static SelectedVendorListPriceOffer Offer(Guid productId, Guid branchId) =>
        new(productId, VendorId, branchId, VendorProductId, Quantity: 1, MinimumQuantity: null);

    private static FakeFieldSales RestrictedScope() =>
        new(
            FieldSalesVisitorScopeStatus.Available,
            new FieldSalesVisitorScope(
                Restricted: true,
                SalesLineId: Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
                VendorBranchId: VisitorBranch,
                ProductIds: new HashSet<Guid> { AllowedProduct }));

    private sealed class FixedClock : IDateTimeProvider
    {
        public DateTime UtcNow { get; } = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        public DateTime Now => UtcNow;
    }

    private sealed class FakeFieldSales(
        FieldSalesVisitorScopeStatus status,
        FieldSalesVisitorScope? scope) : IFieldSalesApi
    {
        public int Calls { get; private set; }

        public Task<FieldSalesVisitorScopeLookup> GetVisitorSalesScopeAsync(
            Guid subjectId,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(new FieldSalesVisitorScopeLookup(status, scope));
        }
    }

    private sealed class ProbeConnectionFactory : IDbConnectionFactory, IDisposable
    {
        private readonly ProbeConnection _connection = new();

        public int Opens { get; private set; }

        public int Commands => _connection.Commands;

        public ValueTask<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
        {
            Opens++;
            return ValueTask.FromResult<DbConnection>(_connection);
        }

        public void Dispose() => _connection.Dispose();
    }

    private sealed class ProbeConnection : DbConnection
    {
        public const string PricingSql = "system-path-pricing-sql";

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
            throw new InvalidOperationException(PricingSql);

        protected override DbCommand CreateDbCommand()
        {
            Commands++;
            throw new InvalidOperationException(PricingSql);
        }
    }

    private sealed class UnusedCustomerApi : ICustomerApi
    {
        public Task<ImportCustomersResponse> ImportCustomersAsync(
            ImportCustomersRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ImportStoresResponse> ImportStoresAsync(
            ImportStoresRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ImportStoreVendorBranchesResponse> ImportStoreVendorBranchesAsync(
            ImportStoreVendorBranchesRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Guid>> GetStoreVendorBranchIdsAsync(
            Guid storeId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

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
}
