using OrderPro.BuildingBlocks.Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Design;

namespace OrderPro.Modules.Finance.Infrastructure.Database;

internal sealed class FinanceDesignTimeFactory : IDesignTimeDbContextFactory<FinanceDbContext>
{
    public FinanceDbContext CreateDbContext(string[] args) =>
        new(ModuleDesignTimeOptions.Create<FinanceDbContext>("FinanceDesignTime", Schemas.Finance));
}
