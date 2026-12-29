using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Customers.Application.CustomerCategories.Commands.Create;
using OrderPro.Modules.Customers.Application.CustomerCategories.Commands.Delete;
using OrderPro.Modules.Customers.Application.CustomerCategories.Commands.Update;
using OrderPro.Modules.Customers.Application.Customers.Commands.AssignCustomerCategory;
using OrderPro.Modules.Customers.Application.Customers.Commands.DeleteCustomer;
using OrderPro.Modules.Customers.Application.Customers.Commands.DeleteCustomerMembership;
using OrderPro.Modules.Customers.Application.Customers.Commands.GrantCustomerAccess;
using OrderPro.Modules.Customers.Application.Customers.Commands.GrantCustomerMembership;
using OrderPro.Modules.Customers.Application.Customers.Commands.GrantStoreAccess;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;
using OrderPro.Modules.Customers.Application.Customers.Commands.RemoveCustomerCategory;
using OrderPro.Modules.Customers.Application.Customers.Commands.RestoreCustomer;
using OrderPro.Modules.Customers.Application.Customers.Commands.RevokeStoreAccess;
using OrderPro.Modules.Customers.Application.Customers.Commands.SetCustomerCreditLimit;
using OrderPro.Modules.Customers.Application.Stores.Commands.Activation;
using OrderPro.Modules.Customers.Domain.CustomerCategories;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCategoryMemberships;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMemberships;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreAccessGrants;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public Task Customer_category_commands_reject_stale_versions_and_commit_only_valid_membership_changes() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            (Guid customer, _, _) = await SeedCustomerAndStoresAsync(provider, ct);
            var create = new CreateCustomerCategoryCommand("Retail", "retail", "Retail customers", "#000000");
            Assert.IsType<ValidationError>((await SendCommandAsync(provider, create with { Color = "" }, ct)).Error);
            Guid category = (await SendCommandAsync(provider, create, ct)).Value;
            Assert.Equal(CustomerCategoryErrors.SlugAlreadyExists(create.Slug), (await SendCommandAsync(provider, create, ct)).Error);

            string rowVersion = "";
            await VerifyCommandStateAsync(provider, async db =>
            {
                CustomerCategory saved = await db.Set<CustomerCategory>().SingleAsync(ct);
                Assert.Equal(category, saved.Id);
                Assert.Equal(create.Slug, saved.Slug);
                rowVersion = Convert.ToBase64String(saved.RowVersion);
            });
            var update = new UpdateCustomerCategoryCommand(category, "Retail revised", create.Slug, create.Description, "#ABCDEF", 1, true, rowVersion);
            Assert.Equal(CustomerCategoryErrors.InvalidRowVersion,
                (await SendCommandAsync(provider, update with { RowVersion = "malformed!" }, ct)).Error);
            Assert.True((await SendCommandAsync(provider, update, ct)).IsSuccess);
            Assert.Equal(CustomerCategoryErrors.ConcurrencyConflict, (await SendCommandAsync(provider, update with { Name = "Stale" }, ct)).Error);
            Assert.Equal(CustomerErrors.InvalidCategories,
                (await SendCommandAsync(provider, new AssignCustomerCategoryCommand(customer, [category, Guid.NewGuid()]), ct)).Error);
            await VerifyCommandStateAsync(provider, async db =>
            {
                CustomerCategory saved = await db.Set<CustomerCategory>().SingleAsync(ct);
                Assert.Equal(update.Name, saved.Name);
                Assert.NotEqual(rowVersion, Convert.ToBase64String(saved.RowVersion));
                Assert.Empty(await db.Set<CustomerCategoryMembership>().ToListAsync(ct));
            });

            var assign = new AssignCustomerCategoryCommand(customer, [category, category]);
            Assert.True((await SendCommandAsync(provider, assign, ct)).IsSuccess);
            Assert.True((await SendCommandAsync(provider, assign, ct)).IsSuccess);
            await VerifyCommandStateAsync(provider, async db =>
            {
                CustomerCategoryMembership saved = await db.Set<CustomerCategoryMembership>().SingleAsync(ct);
                Assert.Equal(customer, saved.CustomerId);
                Assert.Equal(category, saved.CategoryId);
            });
            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                ICustomerCommandRepository repository = scope.ServiceProvider.GetRequiredService<ICustomerCommandRepository>();
                Assert.True(await repository.HasCategoryMembershipAsync(customer, category, ct));
                Assert.False(await repository.HasCategoryMembershipAsync(customer, Guid.NewGuid(), ct));
            }

            var remove = new RemoveCustomerCategoryCommand(customer, category);
            Assert.True((await SendCommandAsync(provider, remove, ct)).IsSuccess);
            Assert.Equal(CustomerErrors.CategoryNotAssigned, (await SendCommandAsync(provider, remove, ct)).Error);
            Assert.True((await SendCommandAsync(provider, new DeleteCustomerCategoryCommand(category), ct)).IsSuccess);
            Assert.Equal(CustomerCategoryErrors.NotFound(category),
                (await SendCommandAsync(provider, new DeleteCustomerCategoryCommand(category), ct)).Error);
            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.Empty(await db.Set<CustomerCategoryMembership>().ToListAsync(ct));
                Assert.Empty(await db.Set<CustomerCategory>().ToListAsync(ct));
                Assert.Equal(customer, (await db.Set<Customer>().SingleAsync(ct)).Id);
            });
        });

    [Fact]
    public Task Customer_access_commands_persist_unique_grants_and_reject_cross_customer_assignments_atomically() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            (Guid customer, Guid store, Guid otherStore) = await SeedCustomerAndStoresAsync(provider, ct, includeOtherCustomer: true);
            var user = Guid.NewGuid();
            var invalid = new GrantCustomerAccessCommand(user, [new(customer, [store, otherStore])]);
            Assert.Equal(StoreErrors.NotFound(otherStore), (await SendCommandAsync(provider, invalid, ct)).Error);
            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.Empty(await db.Set<CustomerMembership>().ToListAsync(ct));
                Assert.Empty(await db.Set<StoreAccessGrant>().ToListAsync(ct));
            });

            var grant = new GrantCustomerAccessCommand(user, [new(customer, [store])]);
            Assert.True((await SendCommandAsync(provider, grant, ct)).IsSuccess);
            var membershipRequest = new GrantCustomerMembershipCommand(user, customer);
            Assert.True((await SendCommandAsync(provider, membershipRequest, ct)).IsSuccess);
            var storeRequest = new GrantStoreAccessCommand(user, customer, store);
            Assert.True((await SendCommandAsync(provider, storeRequest, ct)).IsSuccess);
            Assert.Equal(StoreErrors.NotFound(otherStore),
                (await SendCommandAsync(provider, storeRequest with { StoreId = otherStore }, ct)).Error);

            var secondUser = Guid.NewGuid();
            Assert.True((await SendCommandAsync(provider, membershipRequest with { UserId = secondUser }, ct)).IsSuccess);
            Assert.True((await SendCommandAsync(provider, storeRequest with { UserId = secondUser }, ct)).IsSuccess);

            Guid membershipId = Guid.Empty;
            Guid storeGrantId = Guid.Empty;
            await VerifyCommandStateAsync(provider, async db =>
            {
                CustomerMembership membership = await db.Set<CustomerMembership>().SingleAsync(row => row.UserId == user, ct);
                Assert.Equal((user, customer), (membership.UserId, membership.CustomerId));
                membershipId = membership.Id;
                StoreAccessGrant storeGrant = await db.Set<StoreAccessGrant>().SingleAsync(row => row.UserId == user, ct);
                Assert.Equal((user, customer, store), (storeGrant.UserId, storeGrant.CustomerId, storeGrant.StoreId));
                storeGrantId = storeGrant.Id;
                Assert.Equal(customer, (await db.Set<CustomerMembership>().SingleAsync(row => row.UserId == secondUser, ct)).CustomerId);
                StoreAccessGrant independentGrant = await db.Set<StoreAccessGrant>().SingleAsync(row => row.UserId == secondUser, ct);
                Assert.Equal((customer, store), (independentGrant.CustomerId, independentGrant.StoreId));
                Assert.Equal(2, await db.Set<CustomerMembership>().CountAsync(ct));
                Assert.Equal(2, await db.Set<StoreAccessGrant>().CountAsync(ct));
            });
            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                ICustomerAccessCommandRepository repository = scope.ServiceProvider.GetRequiredService<ICustomerAccessCommandRepository>();
                Assert.True(await repository.IsMemberAsync(user, customer, ct));
                Assert.False(await repository.IsMemberAsync(Guid.NewGuid(), customer, ct));
                Assert.Equal([store], await repository.GetStoreGrantIdsAsync(user, customer, ct));
            }

            var revoke = new RevokeStoreAccessCommand(storeGrantId);
            Assert.True((await SendCommandAsync(provider, revoke, ct)).IsSuccess);
            Assert.Equal(CustomerErrors.StoreAccessGrantNotFound(storeGrantId), (await SendCommandAsync(provider, revoke, ct)).Error);
            var delete = new DeleteCustomerMembershipCommand(membershipId);
            Assert.True((await SendCommandAsync(provider, delete, ct)).IsSuccess);
            Assert.Equal(CustomerErrors.MembershipNotFound(membershipId), (await SendCommandAsync(provider, delete, ct)).Error);

            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.Equal(secondUser, (await db.Set<CustomerMembership>().SingleAsync(ct)).UserId);
                Assert.Equal(secondUser, (await db.Set<StoreAccessGrant>().SingleAsync(ct)).UserId);
                Assert.Equal(2, await db.Set<Store>().CountAsync(ct));
            });
        });

    [Fact]
    public Task Restore_and_store_activation_commands_enforce_state_and_persist_their_own_changes() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            (Guid customer, Guid store, _) = await SeedCustomerAndStoresAsync(provider, ct);
            var restore = new RestoreCustomerCommand(customer);
            var missing = Guid.NewGuid();
            Assert.Equal(CustomerErrors.NotFound(missing),
                (await SendCommandAsync(provider, new RestoreCustomerCommand(missing), ct)).Error);
            Assert.Equal(CustomerErrors.NotDeleted, (await SendCommandAsync(provider, restore, ct)).Error);
            Assert.Equal(StoreErrors.NotFound(missing),
                (await SendCommandAsync(provider, new StoreActivationCommand(missing, false), ct)).Error);
            Assert.True((await SendCommandAsync(provider, new StoreActivationCommand(store, false), ct)).IsSuccess);
            await VerifyCommandStateAsync(provider, async db =>
                Assert.False((await db.Set<Store>().SingleAsync(ct)).IsActive));

            Assert.True((await SendCommandAsync(provider, new DeleteCustomerCommand(customer), ct)).IsSuccess);
            Assert.True((await SendCommandAsync(provider, restore, ct)).IsSuccess);
            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.False((await db.Set<Customer>().SingleAsync(ct)).IsDeleted);
                Assert.False((await db.Set<Store>().SingleAsync(ct)).IsActive);
            });
            Assert.True((await SendCommandAsync(provider, new StoreActivationCommand(store, true), ct)).IsSuccess);
            await VerifyCommandStateAsync(provider, async db =>
                Assert.True((await db.Set<Store>().SingleAsync(ct)).IsActive));
        });

    [Fact]
    public Task Set_credit_limit_commits_one_receipt_and_drops_stale_or_rejected_reservations() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            (Guid customer, _, _) = await SeedCustomerAndStoresAsync(provider, ct);
            string version = "";
            await VerifyCommandStateAsync(provider, async db =>
                version = Convert.ToBase64String((await db.Set<Customer>().SingleAsync(ct)).RowVersion));
            var request = new SetCustomerCreditLimitCommand(customer, 100m, version, "credit-limit-01");
            Assert.Equal(CustomerErrors.InvalidRowVersion, (await SendCommandAsync(provider, request with { RowVersion = "invalid!" }, ct)).Error);
            Assert.True((await SendCommandAsync(provider, request, ct)).IsSuccess);
            Assert.True((await SendCommandAsync(provider, request, ct)).IsSuccess);
            Assert.Equal(CustomerErrors.IdempotencyConflict,
                (await SendCommandAsync(provider, request with { CreditLimit = 200m }, ct)).Error);
            Assert.Equal(CustomerErrors.ConcurrencyConflict,
                (await SendCommandAsync(provider, request with { CreditLimit = 200m, IdempotencyKey = "stale-limit" }, ct)).Error);

            await VerifyCommandStateAsync(provider, async db =>
            {
                Customer saved = await db.Set<Customer>().SingleAsync(ct);
                Assert.Equal(customer, saved.Id);
                Assert.Equal(100m, saved.CreditLimit);
                Assert.NotEqual(version, Convert.ToBase64String(saved.RowVersion));
                Assert.Equal(customer, (await db.Set<IdempotencyRecord>().SingleAsync(ct)).ResourceId);
            });
        });

    private static async Task<(Guid Customer, Guid Store, Guid OtherStore)> SeedCustomerAndStoresAsync(
        ServiceProvider provider, CancellationToken ct, bool includeOtherCustomer = false)
    {
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        IServiceProvider services = scope.ServiceProvider;
        ICustomerCommandRepository customers = services.GetRequiredService<ICustomerCommandRepository>();
        IStoreCommandRepository stores = services.GetRequiredService<IStoreCommandRepository>();
        Customer customer = NewCustomer(Guid.NewGuid());
        Store store = Store.Create(customer.Id, "Command test store", "TEST", DateTime.UtcNow).Value;
        customers.Add(customer);
        stores.Add(store);
        Guid otherStore = Guid.Empty;
        if (includeOtherCustomer)
        {
            Customer otherCustomer = NewCustomer(Guid.NewGuid());
            Store alternate = Store.Create(otherCustomer.Id, "Unrelated store", "OTHER", DateTime.UtcNow).Value;
            customers.Add(otherCustomer);
            stores.Add(alternate);
            otherStore = alternate.Id;
        }

        await services.GetRequiredService<ICustomersUnitOfWork>().SaveChangesAsync(ct);
        return (customer.Id, store.Id, otherStore);
    }
}
