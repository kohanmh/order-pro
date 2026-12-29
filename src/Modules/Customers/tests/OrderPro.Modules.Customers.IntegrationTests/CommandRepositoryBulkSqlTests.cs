using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Customers.Application.Customers.Commands.DeleteCustomer;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Stores;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public Task Bulk_customer_repository_selects_requested_rows_and_persists_tracked_changes_through_the_unit_of_work() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            (Guid customer, Guid store, _) = await SeedCustomerAndStoresAsync(provider, ct);
            Guid removed;
            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                IServiceProvider services = scope.ServiceProvider;
                ICustomerCommandRepository repository = services.GetRequiredService<ICustomerCommandRepository>();
                Customer unrelated = NewCustomer(Guid.NewGuid());
                removed = unrelated.Id;
                repository.Add(unrelated);
                await services.GetRequiredService<ICustomersUnitOfWork>().SaveChangesAsync(ct);
            }

            Assert.True((await SendCommandAsync(provider, new DeleteCustomerCommand(removed), ct)).IsSuccess);
            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                IServiceProvider services = scope.ServiceProvider;
                ICustomerCommandRepository repository = services.GetRequiredService<ICustomerCommandRepository>();
                var missing = Guid.NewGuid();
                string code = customer.ToString("N");
                Assert.Empty(await repository.GetByIdsForUpdateAsync([], ct));
                Assert.Empty(await repository.GetByCodesForUpdateAsync([], ct));
                Assert.Empty(await repository.GetCodeOwnersAsync([], ct));
                Assert.Empty(await repository.GetExistingIdsAsync([], ct));
                Assert.Equal(customer, Assert.Single(await repository.GetExistingIdsAsync([customer, removed, missing], ct)));
                Assert.Equal(customer, Assert.Single(await repository.GetCodeOwnersAsync([code, "NONEXISTENT"], ct)).Value);
                Assert.True(await repository.IsCodeTakenAsync(code, null, ct));
                Assert.False(await repository.IsCodeTakenAsync(code, customer, ct));
                Assert.False(await repository.IsCodeTakenAsync(removed.ToString("N"), null, ct));

                Customer byId = Assert.Single(await repository.GetByIdsForUpdateAsync([customer, missing], ct));
                Customer byCode = Assert.Single(await repository.GetByCodesForUpdateAsync([code, "NONEXISTENT"], ct));
                Assert.Same(byId, byCode);
                Customer withStores = Assert.IsType<Customer>(await repository.GetForUpdateAsync(customer, ct));
                Assert.Same(byId, withStores);
                Assert.Equal(store, Assert.Single(withStores.Stores).Id);
                Assert.True(byCode.SetCreditLimit(125m).IsSuccess);
                await services.GetRequiredService<ICustomersUnitOfWork>().SaveChangesAsync(ct);
            }

            await VerifyCommandStateAsync(provider, async db =>
            {
                Customer updated = await db.Set<Customer>().SingleAsync(row => row.Id == customer, ct);
                Assert.Equal(125m, updated.CreditLimit);
                Assert.Equal(customer.ToString("N").ToUpperInvariant(), updated.Code);
                Customer deleted = await db.Set<Customer>().IgnoreQueryFilters().SingleAsync(row => row.Id == removed, ct);
                Assert.True(deleted.IsDeleted);
                Assert.Equal(removed.ToString("N").ToUpperInvariant(), deleted.Code);
                Assert.Equal(customer, (await db.Set<Store>().SingleAsync(ct)).CustomerId);
            });
        });

    [Fact]
    public Task Store_repository_matches_exact_customer_code_pairs_and_does_not_update_cross_pair_candidates() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            (Guid customer, Guid store, Guid otherStore) = await SeedCustomerAndStoresAsync(provider, ct, includeOtherCustomer: true);
            Guid otherCustomer = Guid.Empty;
            await VerifyCommandStateAsync(provider, async db =>
                otherCustomer = (await db.Set<Store>().SingleAsync(row => row.Id == otherStore, ct)).CustomerId);

            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                IServiceProvider services = scope.ServiceProvider;
                IStoreCommandRepository repository = services.GetRequiredService<IStoreCommandRepository>();
                var missing = Guid.NewGuid();
                Assert.Empty(await repository.GetByIdsForUpdateAsync([], ct));
                Assert.Empty(await repository.GetByCustomerCodePairsForUpdateAsync([], ct));
                Assert.Empty(await repository.GetCustomerCodeOwnersAsync([], ct));
                Assert.Empty(await repository.GetExistingIdsAsync([], ct));
                Assert.Equal(store, Assert.Single(await repository.GetExistingIdsAsync([store, missing], ct)));
                (Guid CustomerId, string Code)[] pairs = [(customer, "TEST"), (customer, "OTHER"), (otherCustomer, "MISSING")];
                KeyValuePair<(Guid CustomerId, string Code), Guid> owner = Assert.Single(await repository.GetCustomerCodeOwnersAsync(pairs, ct));
                Assert.Equal(((customer, "TEST"), store), (owner.Key, owner.Value));
                Store byPair = Assert.Single(await repository.GetByCustomerCodePairsForUpdateAsync(pairs, ct));
                Assert.Equal(store, byPair.Id);
                Assert.Same(byPair, Assert.Single(await repository.GetByIdsForUpdateAsync([store, missing], ct)));
                byPair.UpdateIdentity("Tracked pair update", byPair.Code);
                await services.GetRequiredService<ICustomersUnitOfWork>().SaveChangesAsync(ct);
            }

            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.Equal("Tracked pair update", (await db.Set<Store>().SingleAsync(row => row.Id == store, ct)).Name);
                Store untouched = await db.Set<Store>().SingleAsync(row => row.Id == otherStore, ct);
                Assert.Equal((otherCustomer, "Unrelated store", "OTHER"), (untouched.CustomerId, untouched.Name, untouched.Code));
            });
        });
}
