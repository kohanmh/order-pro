using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.Modules.Finance.Domain.Invoices;

namespace OrderPro.Modules.Finance.Infrastructure.Database;

public sealed class FinanceDbContext(DbContextOptions<FinanceDbContext> options) : DbContext(options), IUnitOfWork
{
    internal DbSet<Invoice> Invoices { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.Finance);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FinanceDbContext).Assembly);
    }
}
