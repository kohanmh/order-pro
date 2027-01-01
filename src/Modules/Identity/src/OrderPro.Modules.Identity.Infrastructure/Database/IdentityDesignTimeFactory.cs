using OrderPro.BuildingBlocks.Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Design;

namespace OrderPro.Modules.Identity.Infrastructure.Database;

internal sealed class IdentityDesignTimeFactory : IDesignTimeDbContextFactory<IdentityDbContext>
{
    public IdentityDbContext CreateDbContext(string[] args) => new(ModuleDesignTimeOptions.Create<IdentityDbContext>("IdentityDesignTime", Schemas.Identity));
}
