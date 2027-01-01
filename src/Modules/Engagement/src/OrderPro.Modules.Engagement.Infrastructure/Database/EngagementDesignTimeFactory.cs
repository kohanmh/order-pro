using OrderPro.BuildingBlocks.Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Design;

namespace OrderPro.Modules.Engagement.Infrastructure.Database;

internal sealed class EngagementDesignTimeFactory : IDesignTimeDbContextFactory<EngagementDbContext>
{
    public EngagementDbContext CreateDbContext(string[] args) => new(ModuleDesignTimeOptions.Create<EngagementDbContext>("EngagementDesignTime", Schemas.Engagement));
}
