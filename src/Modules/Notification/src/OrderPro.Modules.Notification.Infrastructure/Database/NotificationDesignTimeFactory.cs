using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Migrations;

namespace OrderPro.Modules.Notification.Infrastructure.Database;

internal sealed class NotificationDesignTimeFactory : IDesignTimeDbContextFactory<NotificationDbContext>
{
    public NotificationDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<NotificationDbContext>()
        .UseSqlServer("Server=127.0.0.1,1;Database=NotificationDesignTime;Integrated Security=true",
            sql => sql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Notification))
        .Options);
}