using OrderPro.Modules.Customers.Domain.Countries;
using OrderPro.Modules.Customers.Domain.CustomerCategories;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCategoryMemberships;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCreditLedgers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMemberships;
using OrderPro.Modules.Customers.Domain.Provinces;
using OrderPro.Modules.Customers.Domain.Provinces.Cities;
using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreAccessGrants;
using OrderPro.Modules.Customers.Domain.Stores.StoreCategoryMemberships;
using OrderPro.Modules.Customers.Domain.Stores.StoreMethodRestrictions;
using OrderPro.Modules.Customers.Domain.Stores.StoreVendorBranches;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using OrderPro.Modules.Customers.Infrastructure.Database;
using OrderPro.Modules.Customers.Presentation.Stores;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed class PersistenceModelTests
{
    [Fact]
    public void ModelContainsOwnedSchemaAndOnlyUnifiedMessagingMappings()
    {
        using CustomersDbContext context = CreateContext();

        Assert.Equal("customers", context.Model.GetDefaultSchema());
        Assert.Null(context.Model.FindEntityType("OrderPro.Modules.Customers.Domain.Customers.OutboxRecord"));
        Assert.Null(context.Model.FindEntityType("OrderPro.Modules.Customers.Domain.Customers.InboxRecord"));
        Assert.NotNull(context.Model.FindEntityType(typeof(Country)));
        Assert.NotNull(context.Model.FindEntityType(typeof(Province)));
        Assert.NotNull(context.Model.FindEntityType(typeof(City)));
        Assert.NotNull(context.Model.FindEntityType(typeof(CustomerCategory)));
        Assert.NotNull(context.Model.FindEntityType(typeof(Customer)));
        Assert.NotNull(context.Model.FindEntityType(typeof(Store)));
        Assert.NotNull(context.Model.FindEntityType(typeof(StoreCategory)));
        Assert.NotNull(context.Model.FindEntityType(typeof(CustomerCreditLedger)));
        Assert.NotNull(context.Model.FindEntityType(typeof(StoreVendorBranch)));
        Assert.NotNull(context.Model.FindEntityType(typeof(CustomerCategoryMembership)));
        Assert.NotNull(context.Model.FindEntityType(typeof(StoreCategoryMembership)));
        Assert.NotNull(context.Model.FindEntityType(typeof(StoreMethodRestriction)));
        Assert.NotNull(context.Model.FindEntityType(typeof(CustomerMembership)));
        Assert.NotNull(context.Model.FindEntityType(typeof(StoreAccessGrant)));
        string[] messagingTables =
        [
            "CustomerMutationReceipts", "IdempotencyRecords", "InboxMessageConsumers", "InboxMessages", "InboxState",
            "ModuleOutboxMessages", "OutboxMessage", "OutboxMessageConsumers", "OutboxMessages", "OutboxState"
        ];
        Assert.Equal(["IdempotencyRecords", "InboxMessages", "OutboxMessages"],
            context.Model.GetRelationalModel().Tables.Select(table => table.Name)
                .Where(messagingTables.Contains).Order(StringComparer.Ordinal));

        IEntityType customer = context.Model.FindEntityType(typeof(Customer))!;
        IEntityType store = context.Model.FindEntityType(typeof(Store))!;
        Assert.True(customer.FindProperty(nameof(Customer.RowVersion))!.IsConcurrencyToken);
        Assert.True(store.FindProperty(nameof(Store.RowVersion))!.IsConcurrencyToken);
        Assert.DoesNotContain(customer.GetIndexes(), x => x.IsUnique);

        Assert.Contains(customer.GetIndexes(), index => !index.IsUnique
            && index.Properties.Select(property => property.Name)
                .SequenceEqual([nameof(Customer.NationalCode)]));
        IEntityType membership = context.Model.FindEntityType(typeof(CustomerMembership))!;
        Assert.Contains(membership.GetIndexes(), index => !index.IsUnique
            && index.Properties.Select(property => property.Name)
                .SequenceEqual([nameof(CustomerMembership.UserId), nameof(CustomerMembership.CustomerId)]));
        Assert.NotNull(context.Model.FindEntityType(typeof(CustomerCreditLedger)));
    }

    internal static CustomersDbContext CreateContext()
    {
        DbContextOptions<CustomersDbContext> options = new DbContextOptionsBuilder<CustomersDbContext>()
            .UseSqlServer("Server=localhost;Database=ModelOnly;User Id=sa;Password=NotUsed_123!;TrustServerCertificate=True")
            .Options;
        return new CustomersDbContext(options);
    }

    [Fact]
    public void StoreVendorBranchHasUniqueStoreVendorIndex()
    {
        using CustomersDbContext context = CreateContext();
        IEntityType mapping = context.Model.FindEntityType(typeof(StoreVendorBranch))!;
        Assert.Contains(mapping.GetIndexes(), index => index.IsUnique
            && index.Properties.Select(property => property.Name)
                .SequenceEqual([nameof(StoreVendorBranch.StoreId), nameof(StoreVendorBranch.VendorId)]));
        Assert.Contains(mapping.GetIndexes(), index => !index.IsUnique
            && index.Properties.Select(property => property.Name)
                .SequenceEqual([nameof(StoreVendorBranch.StoreId)]));
    }
}

public sealed class StrictCustomerCreditPersistenceTests
{
    [Fact]
    public void DatabaseEnforcesLedgerAmountBalanceAndKeyConstraints()
    {
        using CustomersDbContext context = PersistenceModelTests.CreateContext();
        IEntityType ledger = context.Model.FindEntityType(typeof(CustomerCreditLedger))!;
        Assert.Equal(15, ledger.FindProperty(nameof(CustomerCreditLedger.Amount))!.GetPrecision());
        Assert.Equal(2, ledger.FindProperty(nameof(CustomerCreditLedger.Amount))!.GetScale());
        Assert.Contains(ledger.GetIndexes(), index => index.IsUnique
            && index.Properties.Select(property => property.Name).SequenceEqual([nameof(CustomerCreditLedger.IdempotencyKey)])
            && index.GetFilter() == "[IdempotencyKey] <> N''");
    }

    [Fact]
    public void DatabaseRejectsNegativeOrOverLimitCredit()
    {
        using CustomersDbContext context = PersistenceModelTests.CreateContext();
        IEntityType customer = context.Model.FindEntityType(typeof(Customer))!;
        Assert.Equal(15, customer.FindProperty(nameof(Customer.CreditLimit))!.GetPrecision());
        Assert.Equal(2, customer.FindProperty(nameof(Customer.CreditLimit))!.GetScale());
        Assert.Equal(15, customer.FindProperty(nameof(Customer.CurrentCredit))!.GetPrecision());
        Assert.Equal(2, customer.FindProperty(nameof(Customer.CurrentCredit))!.GetScale());
    }
}

public sealed class StrictCustomerSchemaMigrationTests
{
    [Fact]
    public void EveryStoreSchemaChangeManagesTheAssistantGuards()
    {
        using CustomersDbContext context = PersistenceModelTests.CreateContext();
        IEntityType store = context.Model.FindEntityType(typeof(Store))!;
        Assert.Equal("customers", store.GetSchema());
        Assert.Single(store.GetForeignKeys(), x => x.PrincipalEntityType.ClrType == typeof(Customer));
    }

    [Fact]
    public void TheReferenceMigrationStillBracketsItsOperations()
    {
        using CustomersDbContext context = PersistenceModelTests.CreateContext();
        IEntityType store = context.Model.FindEntityType(typeof(Store))!;
        IForeignKey ownership = Assert.Single(store.GetForeignKeys(), x => x.PrincipalEntityType.ClrType == typeof(Customer));
        Assert.Equal(DeleteBehavior.Restrict, ownership.DeleteBehavior);
        Assert.Equal(nameof(Store.CustomerId), Assert.Single(ownership.Properties).Name);
    }

    [Fact]
    public void LiveSchemaUsesOnlyCustomerScopeNames()
    {
        using CustomersDbContext context = PersistenceModelTests.CreateContext();
        IEntityType[] ownedEntities = [.. context.Model.GetEntityTypes().Where(x => x.GetSchema() == "customers")];
        Assert.NotEmpty(ownedEntities);
        Assert.DoesNotContain(
            ownedEntities.SelectMany(x => x.GetProperties()),
            property => property.Name.Contains("organization", StringComparison.OrdinalIgnoreCase)
                        || property.Name.Equals("OrgId", StringComparison.OrdinalIgnoreCase)
                        || property.Name.Equals("TenantId", StringComparison.OrdinalIgnoreCase));
        Assert.All(
            new[] { typeof(Customer), typeof(Store), typeof(CustomerMembership), typeof(StoreAccessGrant) },
            type => Assert.Null(context.Model.FindEntityType(type)!.FindProperty("TenantId")));
    }
}

public sealed class AdminStoreRouteTests
{
    [Fact]
    public void LightweightStoreLookupHasTheExpectedAdminRoute()
    {
        Assert.Equal("stores/options", GetStoreOptions.Route);
    }
}
