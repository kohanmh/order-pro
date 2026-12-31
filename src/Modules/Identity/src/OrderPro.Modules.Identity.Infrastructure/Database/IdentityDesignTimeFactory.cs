using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Migrations;

namespace OrderPro.Modules.Identity.Infrastructure.Database;

internal sealed class IdentityDesignTimeFactory : IDesignTimeDbContextFactory<IdentityDbContext>
{
    public IdentityDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<IdentityDbContext>()
        .UseSqlServer("Server=127.0.0.1,1;Database=IdentityDesignTime;Integrated Security=true",
            sql => sql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Identity))
        .Options);
}
