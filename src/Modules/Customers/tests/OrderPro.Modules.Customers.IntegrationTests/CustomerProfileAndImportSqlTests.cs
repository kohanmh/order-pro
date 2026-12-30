using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.Customers.Application.Customers.Commands.AdjustCustomerCredit;
using OrderPro.Modules.Customers.Application.Customers.Commands.DeleteCustomer;
using OrderPro.Modules.Customers.Application.Customers.Commands.ImportCustomers;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Customers.Commands.UpdateCustomer;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCreditLedgers;
using OrderPro.Modules.Customers.Domain.Stores;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Rejected_customer_import_update_does_not_change_tracked_profile_or_claim_the_code(bool archived) =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            (Guid customer, _, _) = await SeedCustomerAndStoresAsync(provider, ct);
            var actor = Guid.NewGuid();
            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                IServiceProvider services = scope.ServiceProvider;
                ICustomerCommandRepository repository = services.GetRequiredService<ICustomerCommandRepository>();
                Customer existing = Assert.IsType<Customer>(await repository.GetByIdAsync(customer, ct));
                Assert.True(existing.SetCreditLimit(100m).IsSuccess);
                await services.GetRequiredService<ICustomersUnitOfWork>().SaveChangesAsync(ct);
            }
            Assert.True((await SendCommandAsync(provider, new AdjustCustomerCreditCommand(actor, customer, 35m, "Fixture credit", "fixture-credit"), ct)).IsSuccess);
            if (archived)
            {
                Assert.True((await SendCommandAsync(provider, new DeleteCustomerCommand(customer, actor, "Fixture archive"), ct)).IsSuccess);
            }

            var rejected = new ImportCustomerItem(customer, ImportCustomerActions.Update, "change-profile", customer.ToString("N"),
                "Rejected profile name", CreditLimit: 10m);
            var valid = new ImportCustomerItem(Guid.NewGuid(), ImportCustomerActions.Upsert, "new-customer", "IMPORTED", "Valid customer");
            ImportCustomersResult mixed = (await SendCommandAsync(provider, new ImportCustomersCommand([rejected, valid]), ct)).Value;
            Assert.Collection(mixed.Results,
                row => Assert.Equal(new ImportCustomerItemResult(rejected.Id, false, CustomerErrors.CreditLimitBelowUsed.Code), row),
                row => Assert.Equal(new ImportCustomerItemResult(valid.Id, true), row));
            await VerifyCommandStateAsync(provider, async db =>
            {
                Customer saved = await db.Set<Customer>().SingleAsync(row => row.Id == customer, ct);
                Assert.Equal(("Test customer", 100m, 35m), (saved.Name, saved.CreditLimit, saved.CurrentCredit));
                Assert.Equal(archived, saved.IsDeleted);
                Assert.Equal(archived ? "Fixture archive" : null, saved.DeleteReason);
                Assert.Equal(valid.Name, (await db.Set<Customer>().SingleAsync(row => row.Id == valid.Id, ct)).Name);
            });

            ImportCustomerItem corrected = rejected with { Name = "Corrected profile", CreditLimit = 110m };
            for (int attempt = 0; attempt < 2; attempt++)
            {
                ImportCustomersResult replay = (await SendCommandAsync(provider, new ImportCustomersCommand([rejected, corrected]), ct)).Value;
                Assert.Collection(replay.Results, row => Assert.False(row.Succeeded), row => Assert.True(row.Succeeded, row.ErrorCode));
            }
            await VerifyCommandStateAsync(provider, async db =>
            {
                Customer saved = await db.Set<Customer>().SingleAsync(row => row.Id == customer, ct);
                Assert.Equal((corrected.Name, 110m, 35m), (saved.Name, saved.CreditLimit, saved.CurrentCredit));
                Assert.False(saved.IsDeleted);
                List<IdempotencyRecord> receipts = await db.Set<IdempotencyRecord>().ToListAsync(ct);
                Assert.Equal(3, receipts.Count);
                Assert.Single(receipts, row => row.OperationName == "customers.adjust-credit");
                Assert.Equal(2, receipts.Count(row => row.OperationName == "customers.import-customer" && row.ResultVersion == 2 && row.CompletedAtUtc.HasValue));
                Assert.Single(await db.Set<CustomerCreditLedger>().ToListAsync(ct));
                Assert.Empty(await db.Set<OutboxMessage>().ToListAsync(ct));
            });
        });

    [Fact]
    public Task Update_customer_rejects_stale_version_and_reuses_the_key_after_rejected_changes() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            (Guid customer, _, _) = await SeedCustomerAndStoresAsync(provider, ct);
            string versionBeforeChange;
            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                IServiceProvider services = scope.ServiceProvider;
                ICustomerCommandRepository repository = services.GetRequiredService<ICustomerCommandRepository>();
                Customer prerequisite = Assert.IsType<Customer>(await repository.GetByIdAsync(customer, ct));
                versionBeforeChange = Convert.ToBase64String(prerequisite.RowVersion);
                Assert.True(prerequisite.SetCreditLimit(75m).IsSuccess);
                await services.GetRequiredService<ICustomersUnitOfWork>().SaveChangesAsync(ct);
            }

            var request = new UpdateCustomerCommand(customer, "Profile changed", true, versionBeforeChange, "profile-change-01", "", "");
            Assert.Equal(CustomerErrors.InvalidRowVersion,
                (await SendCommandAsync(provider, request with { RowVersion = "bad!" }, ct)).Error);
            var missing = Guid.NewGuid();
            Assert.Equal(CustomerErrors.NotFound(missing),
                (await SendCommandAsync(provider, request with { Id = missing }, ct)).Error);
            Assert.Equal(CustomerErrors.CodeImmutable,
                (await SendCommandAsync(provider, request with { Code = "DIFFERENT" }, ct)).Error);
            Assert.Equal(CustomerErrors.ConcurrencyConflict, (await SendCommandAsync(provider, request, ct)).Error);

            string currentVersion = "";
            await VerifyCommandStateAsync(provider, async db =>
            {
                Customer saved = await db.Set<Customer>().SingleAsync(ct);
                Assert.Equal("Test customer", saved.Name);
                Assert.Equal(75m, saved.CreditLimit);
                Assert.Empty(await db.Set<IdempotencyRecord>().ToListAsync(ct));
                currentVersion = Convert.ToBase64String(saved.RowVersion);
            });
            Assert.True((await SendCommandAsync(provider, request with { RowVersion = currentVersion }, ct)).IsSuccess);
            await VerifyCommandStateAsync(provider, async db =>
            {
                Customer saved = await db.Set<Customer>().SingleAsync(ct);
                Assert.Equal(request.Name, saved.Name);
                Assert.Equal(75m, saved.CreditLimit);
                Assert.Equal(customer, (await db.Set<IdempotencyRecord>().SingleAsync(ct)).ResourceId);
            });
        });

    [Fact]
    public Task Customer_import_archives_and_restores_an_existing_row_by_code_and_rejects_a_duplicate_in_the_batch() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            var id = Guid.NewGuid();
            var actor = Guid.NewGuid();
            var first = new ImportCustomerItem(id, ImportCustomerActions.Upsert, "new-customer", "BULK-A", "Imported customer");
            var second = new ImportCustomerItem(Guid.NewGuid(), ImportCustomerActions.Upsert, "another-customer", "BULK-B", "Unrelated customer");
            var initial = new ImportCustomersCommand([first, second]);
            Assert.All((await SendCommandAsync(provider, initial, ct)).Value.Results, row => Assert.True(row.Succeeded, row.ErrorCode));

            Store firstStore = Store.Create(id, "Imported store", "FIRST", DateTime.UtcNow).Value;
            Store secondStore = Store.Create(second.Id, "Unrelated store", "SECOND", DateTime.UtcNow).Value;
            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                IServiceProvider services = scope.ServiceProvider;
                IStoreCommandRepository stores = services.GetRequiredService<IStoreCommandRepository>();
                stores.Add(firstStore);
                stores.Add(secondStore);
                await services.GetRequiredService<ICustomersUnitOfWork>().SaveChangesAsync(ct);
            }

            ImportCustomerItem archive = first with
            {
                Id = Guid.NewGuid(), Action = ImportCustomerActions.Archive, IdempotencyKey = "archive-customer",
                DeletedByUserId = actor, DeleteReason = "Imported archive"
            };
            Assert.True(Assert.Single((await SendCommandAsync(provider, new ImportCustomersCommand([archive]), ct)).Value.Results).Succeeded);
            await VerifyCommandStateAsync(provider, async db =>
            {
                Customer saved = await db.Set<Customer>().IgnoreQueryFilters().SingleAsync(row => row.Id == id, ct);
                Assert.True(saved.IsDeleted);
                Assert.Equal((actor, archive.DeleteReason), (saved.DeletedByUserId, saved.DeleteReason));
                Assert.Equal(second.Name, (await db.Set<Customer>().SingleAsync(row => row.Id == second.Id, ct)).Name);
                Assert.False((await db.Set<Store>().SingleAsync(row => row.Id == firstStore.Id, ct)).IsActive);
                Assert.True((await db.Set<Store>().SingleAsync(row => row.Id == secondStore.Id, ct)).IsActive);
            });

            // Simulate an existing inconsistent archive and replay its import without changing its audit fields.
            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                IServiceProvider services = scope.ServiceProvider;
                IStoreCommandRepository stores = services.GetRequiredService<IStoreCommandRepository>();
                Store inconsistent = Assert.IsType<Store>(await stores.GetByIdAsync(firstStore.Id, ct));
                Assert.True(inconsistent.SetActive(true, DateTime.UtcNow).IsSuccess);
                await services.GetRequiredService<ICustomersUnitOfWork>().SaveChangesAsync(ct);
            }
            ImportCustomerItem changedArchive = archive with { DeletedByUserId = Guid.NewGuid(), DeleteReason = "Retry" };
            Assert.Equal(CustomerErrors.IdempotencyConflict.Code, Assert.Single((await SendCommandAsync(provider,
                new ImportCustomersCommand([changedArchive]), ct)).Value.Results).ErrorCode);
            await VerifyCommandStateAsync(provider, async db =>
                Assert.True((await db.Set<Store>().SingleAsync(row => row.Id == firstStore.Id, ct)).IsActive));
            // Repair is a distinct business request and therefore needs a distinct key.
            Assert.True(Assert.Single((await SendCommandAsync(provider, new ImportCustomersCommand(
                [changedArchive with { IdempotencyKey = "repair-archive" }]), ct)).Value.Results).Succeeded);
            await VerifyCommandStateAsync(provider, async db =>
            {
                Customer saved = await db.Set<Customer>().IgnoreQueryFilters().SingleAsync(row => row.Id == id, ct);
                Assert.Equal((actor, archive.DeleteReason), (saved.DeletedByUserId, saved.DeleteReason));
                Assert.False((await db.Set<Store>().SingleAsync(row => row.Id == firstStore.Id, ct)).IsActive);
            });

            ImportCustomerItem restore = first with
            {
                Id = Guid.NewGuid(), Action = ImportCustomerActions.Update, IdempotencyKey = "restore-customer",
                Name = "Restored by import", CreditLimit = 25m
            };
            ImportCustomerItem repeat = restore with { Id = Guid.NewGuid(), IdempotencyKey = "duplicate-code", Name = "Rejected duplicate" };
            ImportCustomersResult restored = (await SendCommandAsync(provider, new ImportCustomersCommand([restore, repeat]), ct)).Value;
            Assert.Collection(restored.Results,
                row => Assert.Equal(new ImportCustomerItemResult(restore.Id, true), row),
                row => Assert.Equal(new ImportCustomerItemResult(repeat.Id, false, CustomerErrors.CodeAlreadyExists(first.Code).Code), row));
            await VerifyCommandStateAsync(provider, async db =>
            {
                Customer saved = await db.Set<Customer>().SingleAsync(row => row.Id == id, ct);
                Assert.False(saved.IsDeleted);
                Assert.Null(saved.DeletedByUserId);
                Assert.Equal((restore.Name, restore.CreditLimit), (saved.Name, saved.CreditLimit));
                Assert.Equal(2, await db.Set<Customer>().CountAsync(ct));
                Assert.Equal(second.Name, (await db.Set<Customer>().SingleAsync(row => row.Id == second.Id, ct)).Name);
                Assert.False((await db.Set<Store>().SingleAsync(row => row.Id == firstStore.Id, ct)).IsActive);
            });
        });
}
