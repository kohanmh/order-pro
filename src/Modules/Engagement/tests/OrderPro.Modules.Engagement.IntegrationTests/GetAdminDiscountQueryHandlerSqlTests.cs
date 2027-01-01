using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Engagement.Application.Discounts.Queries;
using OrderPro.Modules.Engagement.Bootstrapper;
using Microsoft.Data.SqlClient;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscounts;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Catalog;
using OrderPro.Modules.Engagement.Application.Abstractions.Customers;
using OrderPro.Modules.Engagement.Application.Abstractions.Pricing;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscount;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.IntegrationTests;

/// <summary>
/// Real-SQL coverage for GetAdminDiscountQueryHandler's QueryMultipleAsync batch.
/// Requires ORDERPRO_ENGAGEMENT_TEST_SQLSERVER (throwaway DB is created and dropped).
/// </summary>
public sealed class GetAdminDiscountQueryHandlerSqlTests
{
    [Fact]
    public async Task Product_discount_without_tiers_returns_empty_tiers()
    {
        await using SqlFixture fixture = await SqlFixture.CreateAsync();
        var discountId = Guid.NewGuid();
        await fixture.InsertDiscountAsync(discountId, "Product no tiers", "PROD-NOTIER", "Product");

        Result<GetAdminDiscountResponse> result = await fixture.HandleAsync(
            new GetAdminDiscountQuery(discountId, "token", DiscountCategory.Product));

        Assert.True(result.IsSuccess);
        Assert.Equal(discountId, result.Value.Id);
        Assert.Equal("Product", result.Value.Category);
        Assert.Empty(result.Value.Tiers);
    }

    [Fact]
    public async Task Volume_percent_tier_maps_percent_value()
    {
        await using SqlFixture fixture = await SqlFixture.CreateAsync();
        var discountId = Guid.NewGuid();
        var tierId = Guid.NewGuid();
        await fixture.InsertDiscountAsync(discountId, "Volume percent", "VOL-PCT", "Volume");
        await fixture.InsertTierAsync(tierId, discountId, 1m, 10m, "Percent", 3.5m, null);

        Result<GetAdminDiscountResponse> result = await fixture.HandleAsync(
            new GetAdminDiscountQuery(discountId, "token", DiscountCategory.Volume));

        Assert.True(result.IsSuccess);
        GetAdminDiscountTierResponse tier = Assert.Single(result.Value.Tiers);
        Assert.Equal(tierId, tier.Id);
        Assert.Equal(3.5m, tier.Percent);
        Assert.Equal("Percent", tier.RewardKind);
        Assert.Equal(1, tier.TierOrder);
        Assert.Equal("Stepped", tier.CalculationBasis);
        Assert.NotNull(tier.Products);
        Assert.NotEmpty(tier.Products);
        Assert.Null(tier.FixedAmount);
        Assert.Empty(tier.GiftOptions);
    }

    [Fact]
    public async Task Volume_gift_choice_tier_loads_option_and_all_items()
    {
        await using SqlFixture fixture = await SqlFixture.CreateAsync();
        var discountId = Guid.NewGuid();
        var tierId = Guid.NewGuid();
        var optionId = Guid.NewGuid();
        var productA = Guid.NewGuid();
        var productB = Guid.NewGuid();
        await fixture.InsertDiscountAsync(discountId, "Volume gift", "VOL-GIFT", "Volume");
        await fixture.InsertTierAsync(tierId, discountId, 2m, null, "GiftChoice", null, null);
        await fixture.InsertGiftOptionAsync(optionId, tierId, sortOrder: 0);
        await fixture.InsertGiftItemAsync(Guid.NewGuid(), optionId, productA, quantity: 1, unit: "Piece");
        await fixture.InsertGiftItemAsync(Guid.NewGuid(), optionId, productB, quantity: 2, unit: "Carton");

        Result<GetAdminDiscountResponse> result = await fixture.HandleAsync(
            new GetAdminDiscountQuery(discountId, "token", DiscountCategory.Volume),
            catalog: new StubCatalogClient(
            [
                new ProductLookupDto(productA, "Gift A"),
                new ProductLookupDto(productB, "Gift B"),
            ]));

        Assert.True(result.IsSuccess);
        GetAdminDiscountTierResponse tier = Assert.Single(result.Value.Tiers);
        Assert.Equal("GiftChoice", tier.RewardKind);
        GetAdminDiscountGiftOptionResponse option = Assert.Single(tier.GiftOptions);
        Assert.Equal(optionId, option.Id);
        Assert.Equal(2, option.Items.Count);
        Assert.Contains(
            option.Items,
            item => item.ProductId == productA && item.Quantity == 1 && item.Unit == "Piece");
        Assert.Contains(
            option.Items,
            item => item.ProductId == productB && item.Quantity == 2 && item.Unit == "Carton");
    }

    [Fact]
    public async Task Missing_id_or_category_mismatch_returns_not_found_without_sql_exception()
    {
        await using SqlFixture fixture = await SqlFixture.CreateAsync();
        var discountId = Guid.NewGuid();
        await fixture.InsertDiscountAsync(discountId, "Product only", "PROD-ONLY", "Product");

        Result<GetAdminDiscountResponse> missing = await fixture.HandleAsync(
            new GetAdminDiscountQuery(Guid.NewGuid(), "token", DiscountCategory.Product));
        Result<GetAdminDiscountResponse> wrongCategory = await fixture.HandleAsync(
            new GetAdminDiscountQuery(discountId, "token", DiscountCategory.Volume));

        Assert.True(missing.IsFailure);
        Assert.Equal("Discounts.NotFound", missing.Error.Code);
        Assert.True(wrongCategory.IsFailure);
        Assert.Equal("Discounts.NotFound", wrongCategory.Error.Code);
    }

    [Fact]
    public async Task Volume_filters_before_paging_without_counting_audiences()
    {
        await using SqlFixture fixture = await SqlFixture.CreateAsync();
        var restricted = Guid.NewGuid();
        await fixture.InsertDiscountAsync(Guid.NewGuid(), "Plan A", "AA", "Volume");
        await fixture.InsertDiscountAsync(restricted, "Plan B", "BB", "Volume");
        await fixture.InsertDiscountAsync(Guid.NewGuid(), "Other", "CC", "Volume");
        await fixture.RestrictAsync(restricted);

        var query = new GetAdminDiscountsQuery(2, 1, "Plan", DiscountCategory.Volume,
            PlanStatus: "running", CustomerCode: "123", SortBy: "name", SortDirection: "asc");
        CancellationToken token = TestContext.Current.CancellationToken;
        PaginatedResult<GetAdminDiscountsResponse> page = (await fixture.ListAsync(query, token)).Value;
        Assert.Equal(2, page.TotalCount);
        GetAdminDiscountsResponse item = Assert.Single(page.Items);
        Assert.Equal(restricted, item.Id);
        Assert.False(item.IsPublic);
        Assert.Null(item.CustomerCount);
        PaginatedResult<GetAdminDiscountsResponse> unfiltered = (await fixture.ListAsync(query with { CustomerCode = null }, token)).Value;
        Assert.False(Assert.Single(unfiltered.Items).IsPublic);
        PaginatedResult<GetAdminDiscountsResponse> first = (await fixture.ListAsync(query with { Page = 1 }, token)).Value;
        Assert.True(Assert.Single(first.Items).IsPublic);
        PaginatedResult<GetAdminDiscountsResponse> invalid = (await fixture.ListAsync(query with { CustomerCode = "bad" }, token)).Value;
        Assert.Equal(0, invalid.TotalCount);
        PaginatedResult<GetAdminDiscountsResponse> noMatch = (await fixture.ListAsync(query with { PlanStatus = "ended" }, token)).Value;
        Assert.Empty(noMatch.Items);
    }

    private sealed class Clock : IDateTimeProvider
    {
        public DateTime UtcNow => new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        public DateTime Now => UtcNow;
    }

    private sealed class Audience : IDiscountAudienceDirectory
    {
        public Task<IReadOnlyDictionary<Guid, int>> CountAsync(
            IReadOnlyCollection<DiscountScope> scopes, string? exactCode, CancellationToken cancellationToken) =>
            exactCode is null
                ? throw new InvalidOperationException("The list must not count audiences.")
                : Task.FromResult<IReadOnlyDictionary<Guid, int>>(scopes.Where(_ => exactCode != "bad")
                    .ToDictionary(s => s.Id, _ => 1));

        public Task<IReadOnlyList<AudienceMember>> SearchAsync(
            DiscountScope scope, string? exactCode, string search, int offset, int limit, CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }

    private sealed class SqlFixture : IAsyncDisposable
    {
        private readonly string _database;
        private readonly SqlConnectionStringBuilder _masterBuilder;
        private readonly SqlConnectionStringBuilder _dbBuilder;

        private SqlFixture(
            string database,
            SqlConnectionStringBuilder masterBuilder,
            SqlConnectionStringBuilder dbBuilder)
        {
            _database = database;
            _masterBuilder = masterBuilder;
            _dbBuilder = dbBuilder;
        }

#pragma warning disable CA2000 // Ownership transfers to caller via await using.
        public static async Task<SqlFixture> CreateAsync()
        {
            string? server = Environment.GetEnvironmentVariable("ORDERPRO_ENGAGEMENT_TEST_SQLSERVER");
            if (string.IsNullOrWhiteSpace(server))
            {
                Assert.Skip("ORDERPRO_ENGAGEMENT_TEST_SQLSERVER is not set.");
            }

            string database = $"OrderPro_Engagement_GetAdminDiscount_{Guid.NewGuid():N}";
            var masterBuilder = new SqlConnectionStringBuilder(server) { InitialCatalog = "master" };
            var dbBuilder = new SqlConnectionStringBuilder(server) { InitialCatalog = database };
            await using (var master = new SqlConnection(masterBuilder.ConnectionString))
            {
                await master.OpenAsync(TestContext.Current.CancellationToken);
                await ExecuteAsync(master, $"CREATE DATABASE [{database}];");
            }

            var fixture = new SqlFixture(database, masterBuilder, dbBuilder);
            try
            {
                await using var connection = new SqlConnection(dbBuilder.ConnectionString);
                await connection.OpenAsync(TestContext.Current.CancellationToken);
                await CreateSchemaAsync(connection);
                return fixture;
            }
            catch
            {
                await fixture.DisposeAsync();
                throw;
            }
        }
#pragma warning restore CA2000

        public async Task<Result<GetAdminDiscountResponse>> HandleAsync(
            GetAdminDiscountQuery query,
            ICatalogClient? catalog = null)
        {

            await using var principal = new EngagementSqlReadPrincipal(_masterBuilder.ConnectionString, _database);
            await principal.CreateAsync(TestContext.Current.CancellationToken);
            await principal.GrantAsync(TestContext.Current.CancellationToken);
            using var configuration = new ConfigurationManager
            {
                ["ConnectionStrings:WriteDatabase"] = _dbBuilder.ConnectionString,
                ["ConnectionStrings:ReadDatabase"] = principal.ConnectionString
            };
            await using ServiceProvider provider = new ServiceCollection().AddLogging().AddEngagementModule(configuration).BuildServiceProvider();
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            var handler = new GetAdminDiscountQueryHandler(
                scope.ServiceProvider.GetRequiredService<IDiscountAdminQueryRepository>(),
                new StubStorageProvider(),
                catalog ?? new StubCatalogClient([]),
                new StubPricingClient(),
                new StubCustomersClient());
            return await handler.Handle(query, TestContext.Current.CancellationToken);
        }

        public async Task<Result<PaginatedResult<GetAdminDiscountsResponse>>> ListAsync(GetAdminDiscountsQuery query, CancellationToken cancellationToken)
        {
            await using var principal = new EngagementSqlReadPrincipal(_masterBuilder.ConnectionString, _database);
            await principal.CreateAsync(cancellationToken);
            await principal.GrantAsync(cancellationToken);
            using var configuration = new ConfigurationManager
            {
                ["ConnectionStrings:WriteDatabase"] = _dbBuilder.ConnectionString,
                ["ConnectionStrings:ReadDatabase"] = principal.ConnectionString
            };
            await using ServiceProvider provider = new ServiceCollection().AddLogging().AddEngagementModule(configuration).BuildServiceProvider();
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            var handler = new GetAdminDiscountsQueryHandler(scope.ServiceProvider.GetRequiredService<IDiscountAdminQueryRepository>(),
                new Clock(), new Audience(), new StubPricingClient());
            return await handler.Handle(query, cancellationToken);
        }

        public Task RestrictAsync(Guid id) => WithConnectionAsync(connection => ExecuteAsync(
            connection, $"INSERT INTO [engagement].DiscountCustomers VALUES (NEWID(), '{id}', NEWID());"));

        public Task InsertDiscountAsync(Guid id, string name, string code, string category) =>
            WithConnectionAsync(connection => ExecuteAsync(
                connection,
                $"""
                INSERT INTO [engagement].Discounts
                    (Id, Name, Code, RequiresCode, Category, ValueKind, Value, MinimumCartAmount,
                     MaximumDiscountAmount, PaymentMethodId, MinimumQuantity, IsExclusive,
                     IsActive, StartsAtUtc, EndsAtUtc, Priority, UsageLimit, UsageCount, ReservedUsageCount,
                     MaximumDiscountedQuantity, DiscountedQuantity, ReservedDiscountedQuantity,
                     ComboRulesJson, OutsourceId, OutsourceProductDiscountGroupId, ImagePath, CreatedAtUtc)
                VALUES
                    ('{id}', N'{name}', N'{code}', 0, N'{category}', N'Percent', 10, 0,
                     0, NULL, 0, 0,
                     1, NULL, NULL, 1, 0, 0, 0, 0, 0, 0,
                     NULL, NULL, NULL, NULL, SYSUTCDATETIME());
                """));

        public Task InsertTierAsync(
            Guid id,
            Guid discountId,
            decimal from,
            decimal? to,
            string rewardKind,
            decimal? percent,
            decimal? fixedAmount) =>
            WithConnectionAsync(connection => ExecuteAsync(
                connection,
                $"""
                INSERT INTO [engagement].DiscountTiers
                    (Id, DiscountId, ThresholdFrom, ThresholdTo, RewardKind, PercentValue, FixedAmount, TierOrder, CalculationBasis, MinQuantity, MaxQuantity, RewardScope)
                VALUES
                    ('{id}', '{discountId}', {from.ToString(System.Globalization.CultureInfo.InvariantCulture)}, {(to is null ? "NULL" : to.Value.ToString(System.Globalization.CultureInfo.InvariantCulture))},
                     N'{rewardKind}',
                     {(percent is null ? "NULL" : percent.Value.ToString(System.Globalization.CultureInfo.InvariantCulture))},
                     {(fixedAmount is null ? "NULL" : fixedAmount.Value.ToString(System.Globalization.CultureInfo.InvariantCulture))},
                     1, N'Unit', {(int)from}, {(to is null ? "NULL" : ((int)to.Value).ToString(System.Globalization.CultureInfo.InvariantCulture))}, 0);
                INSERT INTO [engagement].DiscountTierProducts (Id, DiscountTierId, ProductId)
                VALUES ('{Guid.NewGuid()}', '{id}', '{Guid.NewGuid()}');
                """));

        public Task InsertGiftOptionAsync(Guid id, Guid tierId, int sortOrder) =>
            WithConnectionAsync(connection => ExecuteAsync(
                connection,
                $"""
                INSERT INTO [engagement].DiscountTierGiftOptions (Id, TierId, SortOrder, Title)
                VALUES ('{id}', '{tierId}', {sortOrder}, N'');
                """));

        public Task InsertGiftItemAsync(
            Guid id,
            Guid optionId,
            Guid productId,
            int quantity,
            string unit) =>
            WithConnectionAsync(connection => ExecuteAsync(
                connection,
                $"""
                INSERT INTO [engagement].DiscountTierGiftOptionItems
                    (Id, OptionId, ProductId, Quantity, Unit)
                VALUES ('{id}', '{optionId}', '{productId}', {quantity}, N'{unit}');
                """));

        public async ValueTask DisposeAsync()
        {
            await using var master = new SqlConnection(_masterBuilder.ConnectionString);
            await master.OpenAsync(CancellationToken.None);
            await ExecuteAsync(
                master,
                $"ALTER DATABASE [{_database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_database}];");
        }

        private async Task WithConnectionAsync(Func<SqlConnection, Task> action)
        {
            await using var connection = new SqlConnection(_dbBuilder.ConnectionString);
            await connection.OpenAsync(TestContext.Current.CancellationToken);
            await action(connection);
        }

        private static async Task CreateSchemaAsync(SqlConnection connection)
        {
            await ExecuteAsync(connection, "CREATE SCHEMA [engagement];");
            await ExecuteAsync(
                connection,
                """
                CREATE TABLE [engagement].Discounts (
                    Id uniqueidentifier NOT NULL PRIMARY KEY,
                    Name nvarchar(200) NOT NULL,
                    Code nvarchar(50) NOT NULL,
                    RequiresCode bit NOT NULL,
                    Category nvarchar(20) NOT NULL,
                    ValueKind nvarchar(20) NOT NULL,
                    Value decimal(18,2) NOT NULL,
                    MinimumCartAmount decimal(18,2) NOT NULL,
                    MaximumDiscountAmount decimal(18,2) NOT NULL,
                    PaymentMethodId uniqueidentifier NULL,
                    MinimumQuantity int NOT NULL,
                    IsExclusive bit NOT NULL,
                    IsActive bit NOT NULL,
                    StartsAtUtc datetime2 NULL,
                    EndsAtUtc datetime2 NULL,
                    Priority int NOT NULL,
                    UsageLimit int NOT NULL,
                    UsageCount int NOT NULL,
                    ReservedUsageCount int NOT NULL,
                    MaximumDiscountedQuantity int NOT NULL,
                    DiscountedQuantity int NOT NULL,
                    ReservedDiscountedQuantity int NOT NULL,
                    ComboRulesJson nvarchar(max) NULL,
                    OutsourceId decimal(18,2) NULL,
                    OutsourceProductDiscountGroupId decimal(18,2) NULL,
                    ImagePath nvarchar(1000) NULL,
                    CreatedAtUtc datetime2 NOT NULL,
                    RowVersion rowversion NOT NULL);
                CREATE TABLE [engagement].DiscountTiers (
                    Id uniqueidentifier NOT NULL PRIMARY KEY,
                    DiscountId uniqueidentifier NOT NULL,
                    ThresholdFrom decimal(18,6) NULL,
                    ThresholdTo decimal(18,6) NULL,
                    RewardKind nvarchar(20) NOT NULL,
                    PercentValue decimal(9,4) NULL,
                    FixedAmount decimal(18,2) NULL,
                    TierOrder int NOT NULL,
                    CalculationBasis nvarchar(10) NOT NULL,
                    MinDistinctProducts int NULL,
                    MaxDistinctProducts int NULL,
                    MinQuantity int NULL,
                    MaxQuantity int NULL,
                    MinCartons decimal(18,6) NULL,
                    MaxCartons decimal(18,6) NULL,
                    MinAmount bigint NULL,
                    MaxAmount bigint NULL,
                    RewardScope tinyint NOT NULL DEFAULT 0);
                CREATE TABLE [engagement].DiscountTierProducts (
                    Id uniqueidentifier NOT NULL PRIMARY KEY,
                    DiscountTierId uniqueidentifier NOT NULL,
                    ProductId uniqueidentifier NOT NULL,
                    MinQuantity int NULL,
                    MaxQuantity int NULL,
                    IsRequired bit NOT NULL DEFAULT 0);
                CREATE TABLE [engagement].DiscountTierGiftOptions (
                    Id uniqueidentifier NOT NULL PRIMARY KEY,
                    TierId uniqueidentifier NOT NULL,
                    SortOrder int NOT NULL,
                    Title nvarchar(200) NOT NULL);
                CREATE TABLE [engagement].DiscountTierGiftOptionItems (
                    Id uniqueidentifier NOT NULL PRIMARY KEY,
                    OptionId uniqueidentifier NOT NULL,
                    ProductId uniqueidentifier NOT NULL,
                    Quantity int NOT NULL,
                    Unit nvarchar(20) NOT NULL);
                CREATE TABLE [engagement].DiscountProducts (
                    Id uniqueidentifier NOT NULL, DiscountId uniqueidentifier NOT NULL, ProductId uniqueidentifier NOT NULL, Quantity int NOT NULL);
                CREATE TABLE [engagement].DiscountCatalogCategories (
                    Id uniqueidentifier NOT NULL, DiscountId uniqueidentifier NOT NULL, CategoryId uniqueidentifier NOT NULL);
                CREATE TABLE [engagement].DiscountCustomers (
                    Id uniqueidentifier NOT NULL, DiscountId uniqueidentifier NOT NULL, CustomerId uniqueidentifier NOT NULL);
                CREATE TABLE [engagement].DiscountCustomerCategories (
                    Id uniqueidentifier NOT NULL, DiscountId uniqueidentifier NOT NULL, CustomerCategoryId uniqueidentifier NOT NULL);
                CREATE TABLE [engagement].DiscountStoreCategories (
                    Id uniqueidentifier NOT NULL, DiscountId uniqueidentifier NOT NULL, StoreCategoryId uniqueidentifier NOT NULL);
                CREATE TABLE [engagement].DiscountVendors (
                    Id uniqueidentifier NOT NULL, DiscountId uniqueidentifier NOT NULL, VendorId uniqueidentifier NOT NULL);
                """);
        }

        private static async Task ExecuteAsync(SqlConnection connection, string sql)
        {
            // Throwaway test DB; values are GUIDs/literals generated in this fixture.
#pragma warning disable CA2100
            await using var command = new SqlCommand(sql, connection);
#pragma warning restore CA2100
            await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        }
    }

    internal sealed class StubStorageProvider : IStorageProvider
    {
        public Task<FileUploadResult> UploadAsync(
            string folder,
            Stream stream,
            string fileName,
            string contentType,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<FileUploadResult> UploadAsync(
            string folder,
            Stream stream,
            string fileName,
            string contentType,
            string subFolder,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<FileDownloadResult?> DownloadAsync(
            string folder,
            string fileName,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> DeleteAsync(
            string folder,
            string fileName,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> DeleteAsync(string relativePath, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<FileUrlResult?> GetUrlAsync(
            string folder,
            string fileName,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public string? ResolveFolder(string folder) => folder;

        public Task<bool> ExistsAsync(string relativePath, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<string?> MoveAsync(
            string sourceRelativePath,
            string destinationFolder,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public string ToPublicPath(string? relativePath)
        {
            string path = (relativePath ?? string.Empty).Trim().Replace('\\', '/').Trim('/');
            return path;
        }

        public string ToRelativePath(string? path)
        {
            string value = (path ?? string.Empty).Trim().Replace('\\', '/').Trim('/');
            return value;
        }
    }

    private sealed class StubCatalogClient(IReadOnlyList<ProductLookupDto> products) : ICatalogClient
    {
        public Task<IReadOnlyList<ProductLookupDto>> GetProductsAsync(
            IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ProductLookupDto>>(
                [.. products.Where(product => productIds.Contains(product.Id))]);

        public Task<IReadOnlyDictionary<Guid, string>> GetCategoryNamesAsync(
            IReadOnlyCollection<Guid> categoryIds,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());

        public Task<IReadOnlyList<CatalogCategoryLookupDto>> GetCategoriesAsync(
            IReadOnlyCollection<Guid> categoryIds,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CatalogCategoryLookupDto>>([]);
    }

    private sealed class StubPricingClient : IPricingClient
    {
        public Task<IReadOnlyList<VendorLookupDto>> GetVendorsAsync(
            IReadOnlyCollection<Guid> vendorIds,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<VendorLookupDto>>([]);
    }

    internal sealed class StubCustomersClient : ICustomersClient
    {
        public Task<Result> ValidateCampaignCategoriesAsync(
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            string accessToken,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success());

        public Task<Result<IReadOnlyList<Guid>>> ResolveUserIdsAsync(
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            string accessToken,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<Guid>>([]));

        public Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(
            IReadOnlyList<Guid> customerIds,
            string accessToken,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());

        public Task<IReadOnlyDictionary<Guid, string>> GetStoreCategoryNamesAsync(
            IReadOnlyList<Guid> storeCategoryIds,
            string accessToken,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());

        public Task<IReadOnlyDictionary<Guid, string>> GetCustomerCategoryNamesAsync(
            IReadOnlyList<Guid> customerCategoryIds,
            string accessToken,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());
    }
}
