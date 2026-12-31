using System.Reflection;
using OrderPro.Modules.Ordering.PublicApi;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Customers.Application.Integrations.Ordering;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.StoreCategories.Commands.Create;
using OrderPro.Modules.Customers.Application.StoreCategories.Commands.Delete;
using OrderPro.Modules.Customers.Application.StoreCategories.Commands.Update;
using OrderPro.Modules.Customers.Application.Stores.Commands.AssignStoreCategories;
using OrderPro.Modules.Customers.Application.Stores.Commands.CreateStore;
using OrderPro.Modules.Customers.Application.Stores.Commands.RemoveStoreCategory;
using OrderPro.Modules.Customers.Application.Stores.Commands.UpdateStore;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreCategoryMemberships;
using OrderPro.Modules.Customers.Domain.Stores.StoreMethodRestrictions;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public Task Deleting_a_store_category_removes_only_its_restrictions() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            (Guid customer, _, _) = await SeedCustomerAndStoresAsync(provider, ct);
            var payment = Guid.NewGuid();
            var delivery = Guid.NewGuid();
            Guid deleted = (await SendCommandAsync(provider, new CreateStoreCategoryCommand(
                "Delete category", 0m, false, AllowedPaymentMethodIds: [payment]), ct)).Value;
            Guid other = (await SendCommandAsync(provider, new CreateStoreCategoryCommand(
                "Other category", 0m, false, AllowedDeliveryMethodIds: [delivery]), ct)).Value;

            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                IServiceProvider services = scope.ServiceProvider;
                IStoreCommandRepository stores = services.GetRequiredService<IStoreCommandRepository>();
                stores.Add(Store.Create(deleted, customer, "Same identifier", "SAME", DateTime.UtcNow).Value);
                await stores.ReplaceMethodRestrictionsAsync(deleted, [payment], [], ct);
                await services.GetRequiredService<ICustomersUnitOfWork>().SaveChangesAsync(ct);
            }

            Assert.True((await SendCommandAsync(provider, new DeleteStoreCategoryCommand(deleted), ct)).IsSuccess);
            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.Equal(other, (await db.Set<StoreCategory>().SingleAsync(ct)).Id);
                StoreMethodRestriction[] restrictions = await db.Set<StoreMethodRestriction>().ToArrayAsync(ct);
                Assert.Equal(2, restrictions.Length);
                Assert.Contains(restrictions, row => row.Scope == StoreMethodScope.Store && row.ScopeId == deleted && row.MethodId == payment);
                Assert.Contains(restrictions, row => row.Scope == StoreMethodScope.StoreCategory && row.ScopeId == other && row.MethodId == delivery);
            });
        }, services => services.AddSingleton<IOrderingMethodsClient>(new CommandOrderingStub()));

    [Fact]
    public Task Store_categories_replace_restrictions_and_preserve_scope_after_rejected_changes()
    {
        var ordering = new CommandOrderingStub();
        return WithDatabaseAsync(async (provider, ct) =>
        {
            (_, Guid store, _) = await SeedCustomerAndStoresAsync(provider, ct);
            var payment = Guid.NewGuid();
            var delivery = Guid.NewGuid();
            var create = new CreateStoreCategoryCommand("Default", 5m, true, AllowedPaymentMethodIds: [payment]);
            Guid category = (await SendCommandAsync(provider, create, ct)).Value;
            Guid alternate = (await SendCommandAsync(provider, new CreateStoreCategoryCommand("Alternate", 0m, false), ct)).Value;
            Assert.Equal(StoreCategoryErrors.NameAlreadyExists(create.Name),
                (await SendCommandAsync(provider, create, ct)).Error);
            Assert.Equal(StoreCategoryErrors.DefaultCategoryAlreadyExists,
                (await SendCommandAsync(provider, create with { Name = "Another default" }, ct)).Error);

            var assign = new AssignStoreCategoriesCommand(store, [category, category]);
            Assert.Equal(StoreErrors.InvalidCategories,
                (await SendCommandAsync(provider, assign with { CategoryIds = [category, Guid.NewGuid()] }, ct)).Error);
            Assert.True((await SendCommandAsync(provider, assign, ct)).IsSuccess);
            Assert.True((await SendCommandAsync(provider, assign, ct)).IsSuccess);
            var update = new UpdateStoreCategoryCommand(category, "Default revised", 8m, true, 1, [], [delivery]);
            Assert.Equal(StoreCategoryErrors.DefaultCategoryAlreadyExists,
                (await SendCommandAsync(provider, update with { Id = alternate, Name = "Alternate revised" }, ct)).Error);
            ordering.Validation = new OrderingMethodValidationResult(false, false, false);
            Assert.Equal(CustomerErrors.OrderingMethodsUnavailable, (await SendCommandAsync(provider, update, ct)).Error);
            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.Equal(create.Name, (await db.Set<StoreCategory>().SingleAsync(row => row.Id == category, ct)).Name);
                StoreMethodRestriction restriction = await db.Set<StoreMethodRestriction>().SingleAsync(ct);
                Assert.Equal((StoreMethodScope.StoreCategory, category, payment), (restriction.Scope, restriction.ScopeId, restriction.MethodId));
                StoreCategoryMembership membership = await db.Set<StoreCategoryMembership>().SingleAsync(ct);
                Assert.Equal((store, category), (membership.StoreId, membership.CategoryId));
            });

            ordering.Validation = new OrderingMethodValidationResult(true, true, true);
            Assert.True((await SendCommandAsync(provider, update, ct)).IsSuccess);
            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.Equal(update.Name, (await db.Set<StoreCategory>().SingleAsync(row => row.Id == category, ct)).Name);
                StoreMethodRestriction restriction = await db.Set<StoreMethodRestriction>().SingleAsync(ct);
                Assert.Equal((StoreMethodScope.StoreCategory, category, delivery), (restriction.Scope, restriction.ScopeId, restriction.MethodId));
            });

            var remove = new RemoveStoreCategoryCommand(store, category);
            Assert.True((await SendCommandAsync(provider, remove, ct)).IsSuccess);
            Assert.Equal(StoreErrors.CategoryNotAssigned, (await SendCommandAsync(provider, remove, ct)).Error);
            Assert.True((await SendCommandAsync(provider, new DeleteStoreCategoryCommand(alternate), ct)).IsSuccess);
            Assert.Equal(StoreCategoryErrors.NotFound(alternate),
                (await SendCommandAsync(provider, new DeleteStoreCategoryCommand(alternate), ct)).Error);
            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.Empty(await db.Set<StoreCategoryMembership>().ToListAsync(ct));
                Assert.Equal(category, (await db.Set<StoreCategory>().SingleAsync(ct)).Id);
                Assert.Equal(store, (await db.Set<Store>().SingleAsync(ct)).Id);
            });
        }, services => services.AddSingleton<IOrderingMethodsClient>(ordering));
    }

    [Fact]
    public Task Administrative_store_commands_commit_relationships_and_results_once_across_duplicate_requests()
    {
        var ordering = new CommandOrderingStub();
        return WithDatabaseAsync(async (provider, ct) =>
        {
            (Guid customer, Guid unrelated, _) = await SeedCustomerAndStoresAsync(provider, ct);
            Guid originalCategory = (await SendCommandAsync(provider, new CreateStoreCategoryCommand("First", 0m, false), ct)).Value;
            Guid replacementCategory = (await SendCommandAsync(provider, new CreateStoreCategoryCommand("Replacement", 0m, false), ct)).Value;
            var payment = Guid.NewGuid();
            var delivery = Guid.NewGuid();
            var create = new CreateStoreCommand(Guid.NewGuid(), customer, "Created", "CREATED", "create-store-01",
                CategoryIds: [originalCategory], AllowedPaymentMethodIds: [payment]);

            Assert.Equal(StoreErrors.CustomerNotFound,
                (await SendCommandAsync(provider, create with { CustomerId = Guid.NewGuid() }, ct)).Error);
            ordering.Validation = new OrderingMethodValidationResult(false, false, false);
            Assert.Equal(CustomerErrors.OrderingMethodsUnavailable, (await SendCommandAsync(provider, create, ct)).Error);
            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.Equal(unrelated, (await db.Set<Store>().SingleAsync(ct)).Id);
                Assert.Empty(await db.Set<IdempotencyRecord>().ToListAsync(ct));
            });
            ordering.Validation = new OrderingMethodValidationResult(true, true, true);

            Result<Guid>[] outcomes = await Task.WhenAll(SendCommandAsync(provider, create, ct), SendCommandAsync(provider, create, ct));
            Assert.All(outcomes, outcome => Assert.True(outcome.IsSuccess, outcome.Error.Code));
            Guid store = outcomes[0].Value;
            Assert.Equal(store, outcomes[1].Value);
            Assert.Equal(CustomerErrors.IdempotencyConflict,
                (await SendCommandAsync(provider, create with { Name = "Conflict" }, ct)).Error);
            Assert.Equal(CustomerErrors.IdempotencyConflict,
                (await SendCommandAsync(provider, create with { ActorUserId = Guid.NewGuid() }, ct)).Error);

            string rowVersion = "";
            await VerifyCommandStateAsync(provider, async db =>
            {
                Store saved = await db.Set<Store>().SingleAsync(row => row.Id == store, ct);
                Assert.Equal((customer, create.Name, create.Code), (saved.CustomerId, saved.Name, saved.Code));
                rowVersion = Convert.ToBase64String(saved.RowVersion);
                Assert.Equal(originalCategory, (await db.Set<StoreCategoryMembership>().SingleAsync(ct)).CategoryId);
                Assert.Equal(payment, (await db.Set<StoreMethodRestriction>().SingleAsync(ct)).MethodId);
            });

            var update = new UpdateStoreCommand(store, true, rowVersion, "store-update-01", 5m,
                Name: "Updated", CategoryIds: [replacementCategory], AllowedDeliveryMethodIds: [delivery]);
            Assert.Equal(StoreErrors.InvalidRowVersion,
                (await SendCommandAsync(provider, update with { RowVersion = "bad!" }, ct)).Error);
            Assert.True((await SendCommandAsync(provider, update, ct)).IsSuccess);
            Assert.True((await SendCommandAsync(provider, update, ct)).IsSuccess);
            Assert.Equal(StoreErrors.ConcurrencyConflict,
                (await SendCommandAsync(provider, update with { Name = "Stale", IdempotencyKey = "stale-store" }, ct)).Error);
            await VerifyCommandStateAsync(provider, async db =>
            {
                Store saved = await db.Set<Store>().SingleAsync(row => row.Id == store, ct);
                Assert.Equal(update.Name, saved.Name);
                Assert.NotEqual(rowVersion, Convert.ToBase64String(saved.RowVersion));
                StoreCategoryMembership membership = await db.Set<StoreCategoryMembership>().SingleAsync(ct);
                Assert.Equal((store, replacementCategory), (membership.StoreId, membership.CategoryId));
                StoreMethodRestriction restriction = await db.Set<StoreMethodRestriction>().SingleAsync(ct);
                Assert.Equal((store, delivery), (restriction.ScopeId, restriction.MethodId));
                Assert.Equal(2, await db.Set<IdempotencyRecord>().CountAsync(ct));
                Assert.Equal("TEST", (await db.Set<Store>().SingleAsync(row => row.Id == unrelated, ct)).Code);
            });
        }, services => services.AddSingleton<IOrderingMethodsClient>(ordering));
    }

    [Fact]
    public Task Method_restrictions_use_active_payment_and_delivery_ids_from_Ordering()
    {
        IOrderingMethodsApi ordering = DispatchProxy.Create<IOrderingMethodsApi, ActiveMethods>();
        var methods = (ActiveMethods)ordering;
        return WithDatabaseAsync(async (provider, ct) =>
        {
            var create = new CreateStoreCategoryCommand("Methods", 0m, false,
                AllowedPaymentMethodIds: [methods.Payment], AllowedDeliveryMethodIds: [methods.Delivery]);
            Assert.True((await SendCommandAsync(provider, create with { AllowedPaymentMethodIds = [methods.Delivery] }, ct)).IsFailure);
            Assert.True((await SendCommandAsync(provider, create with { AllowedDeliveryMethodIds = [methods.Payment] }, ct)).IsFailure);
            Guid category = (await SendCommandAsync(provider, create, ct)).Value;
            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.Equal(category, (await db.Set<StoreCategory>().SingleAsync(ct)).Id);
                Guid[] ids = await db.Set<StoreMethodRestriction>().Where(row => row.ScopeId == category)
                    .Select(row => row.MethodId).ToArrayAsync(ct);
                Assert.Equal(2, ids.Length);
                Assert.Contains(methods.Payment, ids);
                Assert.Contains(methods.Delivery, ids);
            });
        }, services => services.AddSingleton(ordering));
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1852", Justification = "DispatchProxy generates the derived type at runtime.")]
    internal class ActiveMethods : DispatchProxy
    {
        public Guid Payment { get; } = Guid.NewGuid();
        public Guid Delivery { get; } = Guid.NewGuid();

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            Assert.Equal(nameof(IOrderingMethodsApi.GetActiveMethodIdsAsync), targetMethod?.Name);
            Guid id = args![0] switch
            {
                "payment" => Payment,
                "delivery" => Delivery,
                _ => throw new InvalidOperationException()
            };
            return Task.FromResult(Result.Success<IReadOnlyList<Guid>>([id]));
        }
    }

    private sealed class CommandOrderingStub : IOrderingMethodsClient
    {
        public OrderingMethodValidationResult Validation { get; set; } = new(true, true, true);

        public Task<OrderingMethodValidationResult> ValidateAsync(
            IReadOnlyCollection<Guid> paymentMethodIds, IReadOnlyCollection<Guid> deliveryMethodIds, CancellationToken cancellationToken = default) =>
            Task.FromResult(Validation);
    }
}
