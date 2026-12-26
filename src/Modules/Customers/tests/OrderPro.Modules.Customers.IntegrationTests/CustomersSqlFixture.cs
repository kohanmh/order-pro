using Microsoft.Data.SqlClient;

namespace OrderPro.Modules.Customers.IntegrationTests;

internal static class CustomersSqlFixture
{
    // Tests that need reads register a keyed factory for their disposable database.
    internal static string ReadConnectionString(string catalog) =>
        new SqlConnectionStringBuilder
        {
            DataSource = "unused",
            InitialCatalog = catalog,
            UserID = "fixture_read",
            Password = "unused"
        }.ConnectionString;
}
