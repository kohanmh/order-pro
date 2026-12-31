using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Bootstrapper;
using OrderPro.Modules.Engagement.Infrastructure;

namespace OrderPro.Modules.Engagement.IntegrationTests;

internal sealed class EngagementSchemeReaderFixture : IAsyncDisposable
{
    private readonly EngagementSqlReadPrincipal _principal;
    private readonly ServiceProvider _provider;
    private readonly AsyncServiceScope _scope;

    private EngagementSchemeReaderFixture(EngagementSqlReadPrincipal principal, ServiceProvider provider, AsyncServiceScope scope)
    {
        _principal = principal;
        _provider = provider;
        _scope = scope;
    }

    public IDiscountSchemeQueryRepository Schemes => _scope.ServiceProvider.GetRequiredService<IDiscountSchemeQueryRepository>();

    public static async Task<EngagementSchemeReaderFixture> CreateAsync(string writer, List<string>? statistics = null)
    {
        var settings = new SqlConnectionStringBuilder(writer);
        var principal = new EngagementSqlReadPrincipal(writer, settings.InitialCatalog);
        try
        {
            CancellationToken ct = TestContext.Current.CancellationToken;
            await principal.CreateAsync(ct);
            await principal.GrantAsync(ct);
            using var configuration = new ConfigurationManager
            {
                ["ConnectionStrings:WriteDatabase"] = writer,
                ["ConnectionStrings:ReadDatabase"] = principal.ConnectionString
            };
            IServiceCollection services = new ServiceCollection().AddLogging().AddEngagementModule(configuration);
            if (statistics is not null)
            {
                ServiceDescriptor registration = Assert.Single(services, item => item.IsKeyedService &&
                    item.ServiceType == typeof(IDbConnectionFactory) && Equals(item.ServiceKey, typeof(EngagementQueryModule)));
                services.Remove(registration);
                services.AddKeyedScoped<IDbConnectionFactory>(typeof(EngagementQueryModule),
                    (_, _) => new StatisticsReader(principal.ConnectionString, statistics));
            }

            ServiceProvider provider = services.BuildServiceProvider();
            return new EngagementSchemeReaderFixture(principal, provider, provider.CreateAsyncScope());
        }
        catch
        {
            await principal.DisposeAsync();
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _scope.DisposeAsync();
        await _provider.DisposeAsync();
        await _principal.DisposeAsync();
    }

    private sealed class StatisticsReader(string connectionString, List<string> messages) : IDbConnectionFactory
    {
        public async ValueTask<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
        {
            SqlConnection connection = new(connectionString);
            try
            {
                await connection.OpenAsync(cancellationToken);
                connection.InfoMessage += (_, args) => messages.Add(args.Message);
                await using SqlCommand stats = connection.CreateCommand();
                stats.CommandText = "SET STATISTICS IO ON; SET STATISTICS TIME ON;";
                await stats.ExecuteNonQueryAsync(cancellationToken);
                return connection;
            }
            catch
            {
                await connection.DisposeAsync();
                throw;
            }
        }
    }
}