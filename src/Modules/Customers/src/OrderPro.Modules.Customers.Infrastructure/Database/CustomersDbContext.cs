using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Domain.Customers;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Customers.Domain.CustomerCategories;
using OrderPro.Modules.Customers.Domain.Countries;
using OrderPro.Modules.Customers.Domain.Provinces;
using OrderPro.Modules.Customers.Domain.Cities;
using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Domain.Stores;

namespace OrderPro.Modules.Customers.Infrastructure.Database;

public sealed class CustomersDbContext(DbContextOptions<CustomersDbContext> options) : DbContext(options), IUnitOfWork
{
    internal DbSet<Customer> Customers { get; set; }
    internal DbSet<CustomerCategory> CustomerCategories { get; set; }
    internal DbSet<CustomerMembership> CustomerMemberships { get; set; }
    internal DbSet<CustomerCategoryMembership> CustomerCategoryMemberships { get; set; }
    internal DbSet<CustomerMutationReceipt> CustomerMutationReceipts { get; set; }
    internal DbSet<CustomerCreditLedger> CustomerCreditLedgers { get; set; }
    internal DbSet<City> Cities { get; set; }
    internal DbSet<Province> Provinces { get; set; }
    internal DbSet<Country> Countries { get; set; }
    internal DbSet<Store> Stores { get; set; }
    internal DbSet<StoreCategory> StoreCategories { get; set; }
    internal DbSet<StoreVendorBranch> StoreVendorBranches { get; set; }
    internal DbSet<StoreCategoryMembership> StoreCategoryMemberships { get; set; }
    internal DbSet<StoreMethodRestriction> StoreMethodRestrictions { get; set; }
    internal DbSet<StoreAccessGrant> StoreAccessGrantes { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.Customers);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CustomersDbContext).Assembly);
    }
}
