using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;

namespace OrderPro.BuildingBlocks.Infrastructure.Data;

/// <summary>Creates offline, module-owned SQL Server options for existing EF design-time factories.</summary>
public static class ModuleDesignTimeOptions
{
    public static DbContextOptions<TDbContext> Create<TDbContext>(string database, string schema)
        where TDbContext : ModuleDbContext
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(database);
        ArgumentException.ThrowIfNullOrWhiteSpace(schema);
        var connection = new SqlConnectionStringBuilder
        {
            DataSource = "127.0.0.1,1",
            InitialCatalog = database,
            IntegratedSecurity = true
        };
        return new DbContextOptionsBuilder<TDbContext>()
            .UseSqlServer(connection.ConnectionString,
                sql => sql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, schema))
            .Options;
    }
}