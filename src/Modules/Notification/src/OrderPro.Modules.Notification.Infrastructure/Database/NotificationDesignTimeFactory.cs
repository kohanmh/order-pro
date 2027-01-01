using OrderPro.BuildingBlocks.Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Design;

namespace OrderPro.Modules.Notification.Infrastructure.Database;

internal sealed class NotificationDesignTimeFactory : IDesignTimeDbContextFactory<NotificationDbContext>
{
    public NotificationDbContext CreateDbContext(string[] args) => new(ModuleDesignTimeOptions.Create<NotificationDbContext>("NotificationDesignTime", Schemas.Notification));
}