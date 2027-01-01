using Dapper;
using Microsoft.Data.SqlClient;

namespace OrderPro.Modules.Inventory.IntegrationTests;

internal sealed class InventorySqlReadPrincipal(string adminConnection, string database) : IAsyncDisposable
{
    private readonly string login = $"inventory_read_{Guid.NewGuid():N}";
    private readonly string password = $"Fixture9!{Guid.NewGuid():N}";
    private bool created;
    public string ConnectionString => new SqlConnectionStringBuilder(adminConnection)
    {
        InitialCatalog = database, UserID = login, Password = password,
        IntegratedSecurity = false, Pooling = false
    }.ConnectionString;

    public async Task CreateAsync(CancellationToken cancellationToken)
    {
        var master = new SqlConnectionStringBuilder(adminConnection) { InitialCatalog = "master" };
        await using var connection = new SqlConnection(master.ConnectionString);
        await connection.ExecuteAsync(new CommandDefinition($"CREATE LOGIN [{login}] WITH PASSWORD=N'{password}';", cancellationToken: cancellationToken));
        created = true;
    }

    public async Task GrantAsync(CancellationToken cancellationToken)
    {
        var target = new SqlConnectionStringBuilder(adminConnection) { InitialCatalog = database };
        await using var connection = new SqlConnection(target.ConnectionString);
        await connection.ExecuteAsync(new CommandDefinition(
            $"CREATE USER [{login}] FOR LOGIN [{login}]; GRANT SELECT ON SCHEMA::inventory TO [{login}]; DENY INSERT, UPDATE, DELETE ON SCHEMA::inventory TO [{login}];",
            cancellationToken: cancellationToken));
    }

    public async ValueTask DisposeAsync()
    {
        if (!created)
        {
            return;
        }
        var master = new SqlConnectionStringBuilder(adminConnection) { InitialCatalog = "master" };
        await using var connection = new SqlConnection(master.ConnectionString);
        await connection.ExecuteAsync(new CommandDefinition($"DROP LOGIN [{login}];"));
    }
}