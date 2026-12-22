using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Inbox;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Inbox;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Outbox;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.Customers.Domain.Countries;
using OrderPro.Modules.Customers.Domain.CustomerCategories;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCategoryMemberships;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCreditLedgers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMemberships;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMutationReceipts;
using OrderPro.Modules.Customers.Domain.Provinces;
using OrderPro.Modules.Customers.Domain.Provinces.Cities;
using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreAccessGrants;
using OrderPro.Modules.Customers.Domain.Stores.StoreCategoryMemberships;
using OrderPro.Modules.Customers.Domain.Stores.StoreMethodRestrictions;
using OrderPro.Modules.Customers.Domain.Stores.StoreVendorBranches;
using OrderPro.Modules.Customers.Domain.VendorBranchAccessRequests;

namespace OrderPro.Modules.Customers.Infrastructure.Database;

public sealed class CustomersDbContext(DbContextOptions<CustomersDbContext> options) : ModuleDbContext(options)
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
    internal DbSet<StoreAccessGrant> StoreAccessGrants { get; set; }
    internal DbSet<VendorBranchAccessRequest> VendorBranchAccessRequest { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.Customers);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CustomersDbContext).Assembly);

        modelBuilder.ConfigureModuleMessaging(Schemas.Customers, useCoveringInboxClaimIndex: true);
        // Historical tables remain in the migration model for reconciliation. No legacy worker uses these mappings.
        modelBuilder.ApplyConfiguration(new OutboxMessageConsumerConfiguration());

        modelBuilder.ApplyConfiguration(new InboxMessageConsumerConfiguration());

        modelBuilder.MapModuleConsumerOutbox(Schemas.Customers);
        modelBuilder.MapModuleTransactionalOutbox(Schemas.Customers);
    }
}
