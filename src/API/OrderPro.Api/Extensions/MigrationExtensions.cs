using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Assistant.Infrastructure.Database;
using OrderPro.Modules.Catalog.Infrastructure.Database;
using OrderPro.Modules.Customers.Infrastructure.Database;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;
using OrderPro.Modules.Customers.Infrastructure;
using OrderPro.Modules.Engagement.Infrastructure.Database;
using OrderPro.Modules.Identity.Infrastructure.Database;

namespace OrderPro.Api.Extensions;

internal static class MigrationExtensions
{
    internal static void ApplyMigrations(this IApplicationBuilder app)
    {
        using IServiceScope scope = app.ApplicationServices.CreateScope();

        ApplyMigration<IdentityDbContext>(scope);
        ApplyMigration<AssistantDbContext>(scope);
        ApplyMigration<CatalogDbContext>(scope);
        ApplyMigration<EngagementDbContext>(scope);
    }

    internal static async Task VerifyCustomersSchemaAsync(this IApplicationBuilder app, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = app.ApplicationServices.CreateAsyncScope();
        IDbConnectionFactory read = scope.ServiceProvider.GetRequiredKeyedService<IDbConnectionFactory>(typeof(CustomersQueryModule));
        IDbConnectionFactory write = scope.ServiceProvider.GetRequiredKeyedService<IDbConnectionFactory>(typeof(CustomersWriteModule));
        Guid writeIdentity = await ReadCustomersDatabaseIdentityAsync(write, "WriteDatabase", cancellationToken);
        Guid readIdentity = await ReadCustomersDatabaseIdentityAsync(read, "ReadDatabase", cancellationToken);
        if (readIdentity != writeIdentity)
        {
            throw new InvalidOperationException("Customers ReadDatabase and WriteDatabase must belong to the same logical database.");
        }

        CustomersDbContext context = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();
        IEnumerable<string> applied;
        try
        {
            applied = await context.Database.GetAppliedMigrationsAsync(cancellationToken);
        }
        catch (DbException)
        {
            throw new InvalidOperationException("Customers migration history could not be read using WriteDatabase.");
        }

        if (!context.Database.GetMigrations().ToHashSet(StringComparer.Ordinal).SetEquals(applied))
        {
            throw new InvalidOperationException("Customers migration history does not match this application version. Apply the reviewed Customers migrations separately before starting the API.");
        }
    }

    private static async Task<Guid> ReadCustomersDatabaseIdentityAsync(
        IDbConnectionFactory factory, string connectionName, CancellationToken cancellationToken)
    {
        try
        {
            await using DbConnection connection = await factory.OpenConnectionAsync(cancellationToken);
            await using DbCommand command = connection.CreateCommand();
            command.CommandText = """
                SELECT TRY_CONVERT(uniqueidentifier, value)
                FROM sys.extended_properties
                WHERE class = 3 AND major_id = SCHEMA_ID(N'customers') AND minor_id = 0
                    AND name = N'OrderPro.Customers.LogicalDatabaseId';
                """;
            command.CommandTimeout = 10;
            if (await command.ExecuteScalarAsync(cancellationToken) is Guid identity && identity != Guid.Empty)
            {
                return identity;
            }
        }
        catch (DbException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new InvalidOperationException($"Customers logical database identity could not be read using {connectionName}.");
        }

        throw new InvalidOperationException($"Customers logical database identity is missing or invalid on {connectionName}.");
    }

    private static void ApplyMigration<TDbContext>(IServiceScope scope)
        where TDbContext : DbContext
    {
        using TDbContext context = scope.ServiceProvider.GetRequiredService<TDbContext>();

        context.Database.Migrate();
    }
}
