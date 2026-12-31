using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Migrations;

namespace OrderPro.Modules.Finance.Infrastructure.Database;

internal sealed class FinanceDesignTimeFactory : IDesignTimeDbContextFactory<FinanceDbContext>
{
    public FinanceDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<FinanceDbContext>()
            .UseSqlServer("Server=127.0.0.1,1;Database=FinanceDesignTime;Integrated Security=true",
                sql => sql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Finance))
            .Options);
}
