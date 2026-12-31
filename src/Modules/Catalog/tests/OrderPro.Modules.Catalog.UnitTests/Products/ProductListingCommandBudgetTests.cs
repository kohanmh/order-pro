using OrderPro.Modules.Catalog.Bootstrapper;
using OrderPro.Modules.Catalog.Application.ProductStockAlerts.Queries;
using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Application.Products.Queries;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Infrastructure;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.UnitTests.Products;

public sealed class ProductListingCommandBudgetTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Pending_alert_lookup_propagates_read_failure_or_cancellation(bool cancel)
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var failure = new InvalidOperationException("Stock alert read failed.");
        var database = new RecordedReads
        {
            BeforeRead = token =>
            {
                Assert.Equal(cancellation.Token, token);
                if (cancel)
                {
                    cancellation.Cancel();
                    token.ThrowIfCancellationRequested();
                }

                throw failure;
            }
        };
        using ServiceProvider provider = CreateServices(database);
        using IServiceScope scope = provider.CreateScope();
        IProductStockAlertQueryRepository repository =
            scope.ServiceProvider.GetRequiredService<IProductStockAlertQueryRepository>();

        Task<IReadOnlySet<Guid>> Read() => repository.GetPendingVendorProductIdsAsync(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), [Guid.NewGuid()], cancellation.Token);

        if (cancel)
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(Read);
        }
        else
        {
            Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(Read));
        }

        Assert.Single(database.Commands);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task Pending_alert_lookup_only_reads_for_a_valid_scope_with_candidates(bool missingScope, bool empty)
    {
        var vendorProduct = Guid.NewGuid();
        using DataTable pending = Table("VendorProductId", [typeof(Guid)]);
        pending.Rows.Add(values: [vendorProduct]);
        var database = new RecordedReads();
        database.Readers.Enqueue([pending]);
        using ServiceProvider provider = CreateServices(database);
        using IServiceScope scope = provider.CreateScope();
        IProductStockAlertQueryRepository repository =
            scope.ServiceProvider.GetRequiredService<IProductStockAlertQueryRepository>();

        IReadOnlySet<Guid> result = await repository.GetPendingVendorProductIdsAsync(
            missingScope ? Guid.Empty : Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            empty ? [] : [vendorProduct, vendorProduct, Guid.NewGuid()], TestContext.Current.CancellationToken);

        if (missingScope || empty)
        {
            Assert.Empty(result);
            Assert.Empty(database.Commands);
            Assert.Equal(0, database.Opens);
            return;
        }

        Assert.Equal(vendorProduct, Assert.Single(result));
        string sql = Assert.Single(database.Commands);
        Assert.Equal(1, database.Opens);
        Assert.Contains("alert.UserId = @UserId", sql, StringComparison.Ordinal);
        Assert.Contains("alert.CustomerId = @CustomerId", sql, StringComparison.Ordinal);
        Assert.Contains("alert.StoreId = @StoreId", sql, StringComparison.Ordinal);
        Assert.Contains("alert.Status = @PendingStatus", sql, StringComparison.Ordinal);
        Assert.Contains("OPENJSON(@VendorProductIds)", sql, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Restricted_scope_reads_one_tree_and_excludes_unrelated_categories()
    {
        var root = Guid.NewGuid();
        var child = Guid.NewGuid();
        var missingRoot = Guid.NewGuid();
        var unrelated = Guid.NewGuid();
        using DataTable tree = Table("Id|ParentId|Slug|IsActive", [typeof(Guid), typeof(Guid), typeof(string), typeof(bool)]);
        tree.Rows.Add(values: [root, DBNull.Value, "root", true]);
        tree.Rows.Add(values: [child, root, "inactive-child", false]);
        tree.Rows.Add(values: [unrelated, DBNull.Value, "unrelated", true]);
        var database = new RecordedReads();
        database.Readers.Enqueue([tree]);
        using ServiceProvider provider = CreateServices(database);
        using IServiceScope scope = provider.CreateScope();
        IProductCardQueryRepository repository = scope.ServiceProvider.GetRequiredService<IProductCardQueryRepository>();

        Result<HashSet<Guid>?> result = await UserCategoryScope.ExpandAsync(
            new CatalogCategoryScopeTests.FixedAccess(new ProductCategoryGrant(true, [root, missingRoot])),
            repository, Guid.NewGuid(), TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        HashSet<Guid> allowed = Assert.IsType<HashSet<Guid>>(result.Value);
        Assert.True(allowed.SetEquals([root, child, missingRoot]));
        Assert.True(UserCategoryScope.Allows(allowed, [child]));
        Assert.False(UserCategoryScope.Allows(allowed, [unrelated]));
        Assert.False(UserCategoryScope.Allows(allowed, []));
        Assert.Equal(1, database.Opens);
        Assert.Contains("FROM [catalog].Categories", Assert.Single(database.Commands), StringComparison.Ordinal);
        Assert.Equal(1, database.PrimaryChecks);
    }

    [Fact]
    public async Task Current_category_scope_fails_closed_before_reading_replica_data()
    {
        var database = new RecordedReads { PrimaryUpdateability = "READ_ONLY" };
        using ServiceProvider provider = CreateServices(database);
        using IServiceScope scope = provider.CreateScope();
        IProductCardQueryRepository repository = scope.ServiceProvider.GetRequiredService<IProductCardQueryRepository>();
        await Assert.ThrowsAsync<InvalidOperationException>(() => UserCategoryScope.ExpandAsync(
            new CatalogCategoryScopeTests.FixedAccess(new ProductCategoryGrant(true, [Guid.NewGuid()])),
            repository, Guid.NewGuid(), TestContext.Current.CancellationToken));
        Assert.Equal(1, database.PrimaryChecks);
        Assert.Empty(database.Commands);
    }

    [Fact]
    public async Task Current_listing_scope_validates_primary_before_count()
    {
        var database = new RecordedReads();
        using ServiceProvider provider = CreateServices(database);
        using IServiceScope scope = provider.CreateScope();
        IProductListingQueryRepository repository = scope.ServiceProvider.GetRequiredService<IProductListingQueryRepository>();
        var filter = new ProductListingFilter("", "", null, [], [], null, null, false, false, 0, 10, null,
            RequiresCurrentScope: true);
        Assert.Equal(2, await repository.CountAsync(filter, TestContext.Current.CancellationToken));
        Assert.Equal(1, database.PrimaryChecks);
        Assert.Single(database.Commands);
    }

    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 2)]
    public async Task Public_page_keeps_count_page_and_single_optional_card_batch(bool emptyPage, int expectedCommands)
    {
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        using DataTable page = Table("Id|Name|BrandId|TaxRateId|Unit|MinOrderQuantity|MaxOrderQuantity|PackSize|PiecesPerCarton|BasePrice|IsActive|IsFeatured|SortOrder|UpdatedAtUtc|VendorId",
            [typeof(Guid), typeof(string), typeof(Guid), typeof(Guid), typeof(string), typeof(int), typeof(int), typeof(int), typeof(int), typeof(decimal), typeof(bool), typeof(bool), typeof(int), typeof(DateTime), typeof(Guid)]);
        if (!emptyPage)
        {
            page.Rows.Add(values: [firstId, "First", DBNull.Value, DBNull.Value, "Piece", 1, 10, 1, 1, 10m, true, false, 0, DateTime.UnixEpoch, DBNull.Value]);
            page.Rows.Add(values: [secondId, "Second", DBNull.Value, DBNull.Value, "Piece", 1, 10, 1, 1, 20m, true, false, 0, DateTime.UnixEpoch, DBNull.Value]);
        }

        using DataTable brands = Table("Id|Name|Slug|LatinName|ImagePath|Priority|IsActive|IsFavourite",
            [typeof(Guid), typeof(string), typeof(string), typeof(string), typeof(string), typeof(int), typeof(bool), typeof(bool)]);
        using DataTable links = Table("ProductId|CategoryId", [typeof(Guid), typeof(Guid)]);
        using DataTable categories = Table("Id|Name|Slug|ParentId|ImagePath|SortOrder|TaxRateId|IsActive",
            [typeof(Guid), typeof(string), typeof(string), typeof(Guid), typeof(string), typeof(int), typeof(Guid), typeof(bool)]);
        using DataTable taxes = Table("Id|Name|Percent|IsDefault|IsActive|CreatedAtUtc",
            [typeof(Guid), typeof(string), typeof(decimal), typeof(bool), typeof(bool), typeof(DateTime)]);
        using DataTable images = Table("Id|ProductId|ImagePath|AltText|IsPrimary|SortOrder",
            [typeof(Guid), typeof(Guid), typeof(string), typeof(string), typeof(bool), typeof(int)]);
        images.Rows.Add(values: [Guid.NewGuid(), secondId, "photo.png", "", true, 0]);
        using DataTable wishes = Table("ProductId", [typeof(Guid)]);
        var database = new RecordedReads();
        database.Readers.Enqueue([page]);
        if (!emptyPage)
        {
            database.Readers.Enqueue([brands, links, categories, taxes, images, wishes]);
        }

        using ServiceProvider provider = CreateServices(database);
        using IServiceScope scope = provider.CreateScope();
        GetProductsQueryHandler handler = CreateHandler(scope.ServiceProvider);
        var request = new GetProductsQuery(1, 25, "", null, null, null, Guid.Empty, Guid.Empty, Guid.Empty);

        Result<PaginatedResult<GetProductsItemResponse>> result = await handler.Handle(request, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(expectedCommands, database.Commands.Count);
        Assert.Equal(expectedCommands, database.Opens);
        Assert.Empty(database.Readers);
        if (emptyPage)
        {
            Assert.Empty(result.Value.Items);
        }
        else
        {
            Assert.Equal(new[] { firstId, secondId }, result.Value.Items.Select(item => item.Id));
            Assert.Null(result.Value.Items[0].Brand);
            Assert.Empty(result.Value.Items[0].Images);
            Assert.Single(result.Value.Items[1].Images);
            Assert.Equal(6, database.Commands[2].Split("SELECT", StringSplitOptions.None).Length - 1);
        }
    }

    [Fact]
    public async Task Invalid_store_context_has_no_catalog_reads()
    {
        var database = new RecordedReads();
        using ServiceProvider provider = CreateServices(database);
        using IServiceScope scope = provider.CreateScope();
        var request = new GetProductsQuery(1, 25, "", null, null, null, Guid.Empty, Guid.NewGuid(), Guid.Empty);

        Result<PaginatedResult<GetProductsItemResponse>> result = await CreateHandler(scope.ServiceProvider).Handle(request, TestContext.Current.CancellationToken);

        Assert.Empty(database.Commands);
        Assert.Equal(0, database.Opens);
        Assert.True(result.IsFailure);
    }

    [Fact]
    public async Task Card_batch_propagates_a_result_shape_error_without_a_retry()
    {
        using DataTable wrongGrid = Table("UnsupportedColumn", [typeof(int)]);
        wrongGrid.Rows.Add(values: [1]);
        var database = new RecordedReads();
        database.Readers.Enqueue([wrongGrid]);
        using ServiceProvider provider = CreateServices(database);
        using IServiceScope scope = provider.CreateScope();
        IProductListingQueryRepository repository = scope.ServiceProvider.GetRequiredService<IProductListingQueryRepository>();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            repository.LoadListingCardsAsync(Guid.Empty, [Guid.NewGuid()], [], TestContext.Current.CancellationToken));

        Assert.Single(database.Commands);
        Assert.Equal(1, database.Opens);
    }

    [Fact]
    public async Task Card_batch_passes_cancellation_to_the_command()
    {
        using var cancellation = new CancellationTokenSource();
        var database = new RecordedReads
        {
            BeforeRead = token =>
            {
                Assert.Equal(cancellation.Token, token);
                cancellation.Cancel();
                token.ThrowIfCancellationRequested();
            }
        };
        using ServiceProvider provider = CreateServices(database);
        using IServiceScope scope = provider.CreateScope();
        IProductListingQueryRepository repository = scope.ServiceProvider.GetRequiredService<IProductListingQueryRepository>();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            repository.LoadListingCardsAsync(Guid.Empty, [Guid.NewGuid()], [], cancellation.Token));

        Assert.Single(database.Commands);
        Assert.Equal(1, database.Opens);
    }

    private static ServiceProvider CreateServices(RecordedReads database)
    {
        using var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:ReadDatabase"] = "Server=unused;Database=unused;User ID=fixture_read;Password=unused",
            ["ConnectionStrings:WriteDatabase"] = "Server=unused;Database=unused;Integrated Security=true",
            ["Catalog:Ordering:BaseUrl"] = "http://127.0.0.1:1/"
        };
        return new ServiceCollection()
            .AddLogging()
            .AddCatalogModule(configuration)
            .AddKeyedSingleton<IDbConnectionFactory>(typeof(OrderPro.Modules.Catalog.Infrastructure.CatalogQueryModule), database)
            .BuildServiceProvider();
    }

    private static GetProductsQueryHandler CreateHandler(IServiceProvider services) =>
        new(services.GetRequiredService<IProductListingQueryRepository>(),
            services.GetRequiredService<IProductCardQueryRepository>(),
            Unused<IIdentityCategoryGrantApi>(), Unused<ICustomerStoreAccessApi>(), Unused<ICustomerDirectoryApi>(),
            Unused<IPricingQueryApi>(), Unused<IStorefrontProductPricing>(), Unused<IInventoryAvailabilityApi>(),
            services.GetRequiredService<IProductStockAlertQueryRepository>(), new SearchProductsImageTests.FakeStorage(),
            NullLogger<GetProductsQueryHandler>.Instance);

    private static T Unused<T>() where T : class => DispatchProxy.Create<T, PublicPageStub>();

    #pragma warning disable CA1852 // DispatchProxy generates a subclass at runtime.
    internal class PublicPageStub : DispatchProxy
    #pragma warning restore CA1852
    {
        protected override object Invoke(MethodInfo? targetMethod, object?[]? args) =>
            targetMethod?.Name == nameof(IStorefrontProductPricing.ApplyAsync)
                ? Task.FromResult((IReadOnlyList<ProductCardResponse>)args![0]!)
                : throw new InvalidOperationException($"Unexpected service call: {targetMethod?.Name}");
    }

    private static DataTable Table(string names, Type[] types)
    {
        var table = new DataTable();
        string[] columns = names.Split('|');
        for (int i = 0; i < columns.Length; i++)
        {
            table.Columns.Add(columns[i], types[i]);
        }
        return table;
    }

    private sealed class RecordedReads : IDbConnectionFactory
    {
        public int Opens { get; private set; }
        public List<string> Commands { get; } = [];
        public int PrimaryChecks { get; private set; }
        public string PrimaryUpdateability { get; init; } = "READ_WRITE";
        public Queue<DataTable[]> Readers { get; } = new();
        public Action<CancellationToken>? BeforeRead { get; init; }

        [SuppressMessage("Reliability", "CA2000", Justification = "The executor owns the connection returned by the factory.")]
        public ValueTask<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Opens++;
            return ValueTask.FromResult<DbConnection>(new Connection(this));
        }

        private sealed class Connection(RecordedReads owner) : DbConnection
        {
            [AllowNull]
            public override string ConnectionString { get; set; } = "";
            public override string Database => "test";
            public override string DataSource => "test";
            public override string ServerVersion => "1";
            public override ConnectionState State => ConnectionState.Open;
            public override void Open() => throw new NotSupportedException();
            public override void Close() { }
            public override void ChangeDatabase(string databaseName) => throw new NotSupportedException();
            protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) => throw new NotSupportedException();
            protected override DbCommand CreateDbCommand() => new Command(this, owner);
        }

        private sealed class Command(DbConnection connection, RecordedReads owner) : DbCommand
        {
            private readonly SqlCommand parameters = new();

            [AllowNull]
            public override string CommandText { get; set; } = "";
            public override int CommandTimeout { get; set; }
            public override CommandType CommandType { get; set; }
            public override bool DesignTimeVisible { get; set; }
            public override UpdateRowSource UpdatedRowSource { get; set; }
            protected override DbConnection? DbConnection { get; set; } = connection;
            protected override DbTransaction? DbTransaction { get; set; }
            protected override DbParameterCollection DbParameterCollection => parameters.Parameters;
            protected override DbParameter CreateDbParameter() => parameters.CreateParameter();
            public override void Cancel() { }
            public override void Prepare() => throw new NotSupportedException();
            public override int ExecuteNonQuery() => throw new NotSupportedException();
            public override object ExecuteScalar()
            {
                if (CommandText.Contains("DATABASEPROPERTYEX", StringComparison.Ordinal))
                {
                    owner.PrimaryChecks++;
                    return owner.PrimaryUpdateability;
                }

                owner.Commands.Add(CommandText);
                return 2;
            }
            protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
            {
                owner.Commands.Add(CommandText);
                return new DataTableReader(owner.Readers.Dequeue());
            }

            protected override Task<DbDataReader> ExecuteDbDataReaderAsync(
                CommandBehavior behavior, CancellationToken cancellationToken)
            {
                owner.Commands.Add(CommandText);
                owner.BeforeRead?.Invoke(cancellationToken);
                return Task.FromResult<DbDataReader>(new DataTableReader(owner.Readers.Dequeue()));
            }
            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    parameters.Dispose();
                }
                base.Dispose(disposing);
            }
        }
    }
}
