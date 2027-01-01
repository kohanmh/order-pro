using Dapper;
using Microsoft.Data.SqlClient;

namespace OrderPro.Modules.Engagement.IntegrationTests;

// A unique, schema-limited SQL login for each disposable provider fixture.
internal sealed class EngagementSqlReadPrincipal : IAsyncDisposable
{
    private readonly string _server;
    private readonly string _database;
    private readonly string _login = $"engagement_read_{Guid.NewGuid():N}";
    private readonly string _password = $"Fixture!{Guid.NewGuid():N}";

    public EngagementSqlReadPrincipal(string server, string database)
    {
        _server = server;
        _database = database;
    }

    public string ConnectionString => new SqlConnectionStringBuilder(_server)
    {
        InitialCatalog = _database,
        UserID = _login,
        Password = _password,
        IntegratedSecurity = false,
        Pooling = false
    }.ConnectionString;

    public async Task CreateAsync(CancellationToken cancellationToken)
    {
        await using SqlConnection master = new(new SqlConnectionStringBuilder(_server) { InitialCatalog = "master" }.ConnectionString);
        await master.OpenAsync(cancellationToken);
        await master.ExecuteAsync(new CommandDefinition($"CREATE LOGIN [{_login}] WITH PASSWORD = '{_password}';", cancellationToken: cancellationToken));
    }

    public async Task GrantAsync(CancellationToken cancellationToken)
    {
        await using SqlConnection database = new(new SqlConnectionStringBuilder(_server) { InitialCatalog = _database }.ConnectionString);
        await database.OpenAsync(cancellationToken);
        await database.ExecuteAsync(new CommandDefinition($"CREATE USER [{_login}] FOR LOGIN [{_login}]; GRANT SELECT ON SCHEMA::[engagement] TO [{_login}];", cancellationToken: cancellationToken));
    }

    public async ValueTask DisposeAsync()
    {
        await using SqlConnection master = new(new SqlConnectionStringBuilder(_server) { InitialCatalog = "master" }.ConnectionString);
        await master.OpenAsync(CancellationToken.None);
        for (int attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                await master.ExecuteAsync(new CommandDefinition($"IF SUSER_ID(N'{_login}') IS NOT NULL DROP LOGIN [{_login}];", cancellationToken: CancellationToken.None));
                return;
            }
            catch (SqlException exception) when (exception.Number == 15434 && attempt < 4)
            {
                await Task.Delay(100);
            }
        }
    }
}