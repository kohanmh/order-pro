using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Migrations;

namespace OrderPro.Modules.Engagement.Infrastructure.Database;

internal sealed class EngagementDesignTimeFactory : IDesignTimeDbContextFactory<EngagementDbContext>
{
    public EngagementDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<EngagementDbContext>()
        .UseSqlServer("Server=127.0.0.1,1;Database=EngagementDesignTime;Integrated Security=true",
            sql => sql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Engagement))
        .Options);
}
