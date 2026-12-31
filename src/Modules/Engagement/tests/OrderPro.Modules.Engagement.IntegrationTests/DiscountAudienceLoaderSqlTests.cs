using Microsoft.Data.SqlClient;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

namespace OrderPro.Modules.Engagement.IntegrationTests;

/// <summary>
/// Candidate-scoped audience checks against a disposable SQL Server.
/// Public discounts stay absent from the dictionary; unmatched restricted
/// discounts stay false.
/// </summary>
public sealed class DiscountAudienceLoaderSqlTests
{
    [Fact]
    public async Task Restricted_discounts_do_not_become_public_for_another_customer()
    {
        string? server = Environment.GetEnvironmentVariable("ORDERPRO_ENGAGEMENT_TEST_SQLSERVER");
        if (string.IsNullOrWhiteSpace(server))
        {
            Assert.Skip("ORDERPRO_ENGAGEMENT_TEST_SQLSERVER is not set.");
        }

        string database = $"OrderPro_Engagement_Audience_{Guid.NewGuid():N}";
        var masterBuilder = new SqlConnectionStringBuilder(server) { InitialCatalog = "master" };
        var dbBuilder = new SqlConnectionStringBuilder(server) { InitialCatalog = database };
        await using (var master = new SqlConnection(masterBuilder.ConnectionString))
        {
            await master.OpenAsync(TestContext.Current.CancellationToken);
            await ExecuteAsync(master, $"CREATE DATABASE [{database}];");
        }

        try
        {
            DiscountAudienceCache.Invalidate();
            await using var connection = new SqlConnection(dbBuilder.ConnectionString);
            await connection.OpenAsync(TestContext.Current.CancellationToken);
            await ExecuteAsync(connection, "CREATE SCHEMA [engagement];");
            await ExecuteAsync(
                connection,
                """
                CREATE TABLE [engagement].DiscountCustomers (
                    Id uniqueidentifier NOT NULL,
                    DiscountId uniqueidentifier NOT NULL,
                    CustomerId uniqueidentifier NOT NULL);
                """);

            var customerA = Guid.NewGuid();
            var customerB = Guid.NewGuid();
            var publicDiscount = Guid.NewGuid();
            var discountA = Guid.NewGuid();
            var discountB = Guid.NewGuid();
            await InsertAudienceAsync(connection, discountA, customerA);
            await InsertAudienceAsync(connection, discountB, customerB);

            Guid[] candidates = [publicDiscount, discountA, discountB];
            await using EngagementSchemeReaderFixture reader = await EngagementSchemeReaderFixture.CreateAsync(dbBuilder.ConnectionString);
            IReadOnlyDictionary<Guid, bool> forA = await reader.Schemes.LoadCustomerAudienceAsync(
                customerA, candidates, TestContext.Current.CancellationToken);
            IReadOnlyDictionary<Guid, bool> forB = await reader.Schemes.LoadCustomerAudienceAsync(
                customerB, candidates, TestContext.Current.CancellationToken);
            IReadOnlyDictionary<Guid, bool> anonymous = await reader.Schemes.LoadCustomerAudienceAsync(
                null, candidates, TestContext.Current.CancellationToken);

            Assert.False(forA.ContainsKey(publicDiscount));
            Assert.True(forA[discountA]);
            Assert.False(forA[discountB]);
            Assert.False(forB.ContainsKey(publicDiscount));
            Assert.False(forB[discountA]);
            Assert.True(forB[discountB]);
            Assert.False(anonymous[discountA]);
            Assert.False(anonymous[discountB]);
            Assert.False(anonymous.ContainsKey(publicDiscount));
        }
        finally
        {
            DiscountAudienceCache.Invalidate();
            await using var master = new SqlConnection(masterBuilder.ConnectionString);
            await master.OpenAsync(TestContext.Current.CancellationToken);
            await ExecuteAsync(
                master,
                $"ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{database}];");
        }
    }

    private static async Task InsertAudienceAsync(SqlConnection connection, Guid discountId, Guid customerId)
    {
        await using var command = new SqlCommand(
            """
            INSERT INTO [engagement].DiscountCustomers (Id, DiscountId, CustomerId)
            VALUES (@Id, @DiscountId, @CustomerId);
            """,
            connection);
        command.Parameters.AddWithValue("@Id", Guid.NewGuid());
        command.Parameters.AddWithValue("@DiscountId", discountId);
        command.Parameters.AddWithValue("@CustomerId", customerId);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    private static async Task ExecuteAsync(SqlConnection connection, string sql)
    {
#pragma warning disable CA2100
        await using var command = new SqlCommand(sql, connection);
#pragma warning restore CA2100
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }
}
