using Dapper;
using Microsoft.Data.SqlClient;

namespace OrderPro.Modules.Catalog.IntegrationTests;

public sealed class VendorListPriceOfferRowMappingSqlTests
{
    // Mirrors GetVendorListPricesQueryHandler.OfferRow. Dapper binds constructors by
    // arity; a five-column SELECT against this six-parameter shape is what Stage hit
    // during Catalog products/by-ids pricing.
    private sealed record OfferRow(
        Guid Id,
        Guid ProductId,
        int? MinimumQuantity,
        Guid VendorBranchId,
        Guid VendorId,
        int? EffectiveQuantity = null);

    [Fact]
    public async Task Direct_vendor_product_select_without_effective_quantity_throws_like_stage()
    {
        await using SqlConnection connection = await OpenAsync();
        await SeedTempOffersAsync(connection);
        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await connection.QueryAsync<OfferRow>(
                """
                SELECT
                    Id,
                    ProductId,
                    MinimumQuantity,
                    VendorBranchId,
                    VendorId
                FROM #VendorOffers
                """));
        Assert.Contains("OfferRow", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Direct_vendor_product_select_with_null_effective_quantity_maps_and_keeps_null()
    {
        await using SqlConnection connection = await OpenAsync();
        await SeedTempOffersAsync(connection);
        OfferRow[] offers = (await connection.QueryAsync<OfferRow>(
            """
            SELECT
                Id,
                ProductId,
                MinimumQuantity,
                VendorBranchId,
                VendorId,
                CAST(NULL AS int) AS EffectiveQuantity
            FROM #VendorOffers
            """)).ToArray();
        Assert.Equal(2, offers.Length);
        Assert.All(offers, offer => Assert.Null(offer.EffectiveQuantity));
        Assert.Contains(offers, offer => offer.MinimumQuantity == 3);
        Assert.Equal(12, offers[0].EffectiveQuantity ?? Math.Max(12, offers[0].MinimumQuantity ?? 1));
    }

    private static async Task<SqlConnection> OpenAsync()
    {
        string? configured = Environment.GetEnvironmentVariable("ORDERPRO_PRICING_COUNT_TEST_SQLSERVER")
            ?? Environment.GetEnvironmentVariable("ORDERPRO_CATALOG_COUNT_TEST_SQLSERVER");
        if (string.IsNullOrWhiteSpace(configured))
        {
            Assert.Skip(
                "ORDERPRO_PRICING_COUNT_TEST_SQLSERVER is not set. This check needs a local SQL Server.");
        }

        var connection = new SqlConnection(configured);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        return connection;
    }

    private static async Task SeedTempOffersAsync(SqlConnection connection)
    {
        await connection.ExecuteAsync(
            """
            IF OBJECT_ID('tempdb..#VendorOffers') IS NOT NULL DROP TABLE #VendorOffers;
            CREATE TABLE #VendorOffers
            (
                Id uniqueidentifier NOT NULL,
                ProductId uniqueidentifier NOT NULL,
                MinimumQuantity int NULL,
                VendorBranchId uniqueidentifier NOT NULL,
                VendorId uniqueidentifier NOT NULL
            );
            INSERT INTO #VendorOffers (Id, ProductId, MinimumQuantity, VendorBranchId, VendorId)
            VALUES
                ('11111111-1111-1111-1111-111111111111', '22222222-2222-2222-2222-222222222222', 3,
                 '33333333-3333-3333-3333-333333333333', '44444444-4444-4444-4444-444444444444'),
                ('55555555-5555-5555-5555-555555555555', '66666666-6666-6666-6666-666666666666', NULL,
                 '77777777-7777-7777-7777-777777777777', '88888888-8888-8888-8888-888888888888');
            """);
    }
}
