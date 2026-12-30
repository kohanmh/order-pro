using System.Reflection;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Customers.Commands.CreateCustomer;
using OrderPro.Modules.Customers.Application.Customers.Commands.SetCustomerCreditLimit;
using OrderPro.Modules.Customers.Application.Stores.Commands.CreateMyStore;
using OrderPro.Modules.Customers.Application.Stores.Commands.PostalInquiry;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMemberships;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Infrastructure.Database;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    // Fixed digest values were captured from the pre-FIX-04 handler projections, not generated
    // using the new definitions. Both tagged and previous untagged representations must replay.
    [Fact]
    public Task Idem04_prior_tagged_untagged_receipts_replay_and_reject_actor_resource_or_payload_mismatch() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            var actor = Guid.Parse("10000000-0000-0000-0000-000000000001");
            var customerId = Guid.Parse("20000000-0000-0000-0000-000000000002");
            var vendor = Guid.Parse("60000000-0000-0000-0000-000000000006");
            var branch = Guid.Parse("70000000-0000-0000-0000-000000000007");
            const string name = "  \u0645\u062d\u0645\u062f  ";
            var command = new CreateCustomerCommand(actor, " ab ", name, "golden-key", " ext ", " ok ",
                FirstName: "", LastName: null, EconomicCode: " ", Phone: " 123 ", CreditLimit: 12.3400m,
                CategoryIds: [branch, Guid.Empty, vendor, branch], OutSourceCompanyID: 17, IsActive: false);
            var setLimit = new SetCustomerCreditLimitCommand(customerId, 12.3400m, " AQID ", "golden-key");
            const string tagged = "v2:rqRdlkKi1EbIBu9u+cxCeK7UQqs9ryCK5bOTrbA0RA4=";
            const string untagged = "aea45d9642a2d446c806ef6ef9cc4278aed442ab3daf208ae5b393adb034440e";
            const string priorLimit = "7f18a1ebb5a8723ea91df66d3b3ea2f7c2780068efc14a8f3f74e752aec9a737";
            const string unknownVersion = "v9:rqRdlkKi1EbIBu9u+cxCeK7UQqs9ryCK5bOTrbA0RA4=";
            const string uppercasePrevious = "AEA45D9642A2D446C806EF6EF9CC4278AED442AB3DAF208AE5B393ADB034440E";
            var unsupportedId = Guid.NewGuid();
            var uppercaseId = Guid.NewGuid();
            DateTime originalTime = new(2026, 12, 30, 8, 0, 0, DateTimeKind.Utc);
            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                CustomersDbContext db = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();
                Customer persisted = NewCustomer(customerId);
                Assert.True(persisted.SetCreditLimit(12.34m).IsSuccess);
                db.AddRange(persisted, CustomerMembership.Create(actor, customerId));
                ModuleIdempotencyStore<CustomersDbContext> store = scope.ServiceProvider.GetRequiredService<ModuleIdempotencyStore<CustomersDbContext>>();
                store.StageCompleted(Guid.NewGuid(), new IdempotencyIdentity("customers.create-customer", "module", "golden-key"), tagged, customerId, DateTime.UtcNow);
                store.StageCompleted(Guid.NewGuid(), new IdempotencyIdentity("customers.create-customer", "module", "golden-previous"), untagged, customerId, DateTime.UtcNow);
                store.StageCompleted(Guid.NewGuid(), new IdempotencyIdentity("customers.set-credit-limit", "module", "golden-key"), priorLimit, customerId, DateTime.UtcNow);
                store.StageCompleted(unsupportedId, new IdempotencyIdentity("customers.create-customer", "module", "golden-unsupported"), unknownVersion, customerId, originalTime);
                store.StageCompleted(uppercaseId, new IdempotencyIdentity("customers.create-customer", "module", "golden-uppercase"), uppercasePrevious, customerId, originalTime);
                await scope.ServiceProvider.GetRequiredService<ICustomersUnitOfWork>().SaveChangesAsync(ct);
            }
            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();
                Assert.Equal(customerId, (await sender.Send(command, ct)).Value);
                Assert.Equal(customerId, (await sender.Send(command with { IdempotencyKey = "golden-previous" }, ct)).Value);
                Assert.Equal(CustomerErrors.IdempotencyConflict, (await sender.Send(command with { IdempotencyKey = "golden-unsupported" }, ct)).Error);
                Assert.Equal(CustomerErrors.IdempotencyConflict, (await sender.Send(command with { IdempotencyKey = "golden-uppercase" }, ct)).Error);
                Assert.Equal(CustomerErrors.IdempotencyConflict, (await sender.Send(command with { ActorUserId = vendor }, ct)).Error);
                Assert.Equal(CustomerErrors.IdempotencyConflict, (await sender.Send(command with { FirstName = null }, ct)).Error);
                Assert.True((await sender.Send(setLimit, ct)).IsSuccess);
                Assert.Equal(CustomerErrors.IdempotencyConflict, (await sender.Send(setLimit with { CustomerId = vendor }, ct)).Error);
                Assert.Equal(CustomerErrors.IdempotencyConflict, (await sender.Send(setLimit with { CreditLimit = 13m }, ct)).Error);
            }
            await using AsyncServiceScope readScope = provider.CreateAsyncScope();
            CustomersDbContext read = readScope.ServiceProvider.GetRequiredService<CustomersDbContext>();
            List<IdempotencyRecord> receipts = await read.Set<IdempotencyRecord>().AsNoTracking().ToListAsync(ct);
            Assert.Equal(5, receipts.Count);
            IdempotencyRecord unsupported = Assert.Single(receipts, x => x.IdempotencyKey == "golden-unsupported");
            IdempotencyRecord uppercase = Assert.Single(receipts, x => x.IdempotencyKey == "golden-uppercase");
            Assert.Equal((unsupportedId, unknownVersion, customerId, originalTime), (unsupported.Id, unsupported.Fingerprint, unsupported.ResourceId!.Value, unsupported.CompletedAtUtc!.Value));
            Assert.Equal((uppercaseId, uppercasePrevious, customerId, originalTime), (uppercase.Id, uppercase.Fingerprint, uppercase.ResourceId!.Value, uppercase.CompletedAtUtc!.Value));
            Assert.Equal(tagged, Assert.Single(receipts, x => x.OperationName == "customers.create-customer" && x.IdempotencyKey == "golden-key").Fingerprint);
            Assert.Equal(untagged, Assert.Single(receipts, x => x.IdempotencyKey == "golden-previous").Fingerprint);
            Assert.Equal(priorLimit, Assert.Single(receipts, x => x.OperationName == "customers.set-credit-limit").Fingerprint);
            Assert.Equal(customerId, (await read.Set<Customer>().AsNoTracking().SingleAsync(ct)).Id);
            Assert.Empty(await read.Set<OutboxMessage>().AsNoTracking().ToListAsync(ct));
        });

    [Fact]
    public Task Idem04_historical_store_payload_replays_original_coverage_without_provider_or_new_receipt()
    {
        IPricingQueryApi pricing = DispatchProxy.Create<IPricingQueryApi, StoreRegistrationSqlTests.PricingStub>();
        var inquiry = new StoreRegistrationSqlTests.TestMyStorePostalInquiryStore();
        return WithDatabaseAsync(async (provider, ct) =>
        {
            var actor = Guid.Parse("10000000-0000-0000-0000-000000000001");
            var customerId = Guid.Parse("20000000-0000-0000-0000-000000000002");
            var storeId = Guid.Parse("30000000-0000-0000-0000-000000000003");
            var verification = Guid.Parse("50000000-0000-0000-0000-000000000005");
            var command = new CreateMyStoreCommand(actor, customerId, storeId, "  \u0645\u062d\u0645\u062f  ", "\u06f1\u06f2\u06f3\u06f4\u06f5\u06f6\u06f7\u06f8\u06f9\u06f0",
                " \u06f1\u06f2 ", " 09\u06f1\u06f2 ", " ", verification);
            const string oldFingerprint = "594def329b525909b610d2c47f09e19c4c9f50a3dc7829f07dded040139641df";
            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                CustomersDbContext db = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();
                Customer customer = NewCustomer(customerId);
                db.AddRange(customer, CustomerMembership.Create(actor, customerId));
                Result<Store> created = Store.Create(storeId, customerId, command.Name, $"SELF-{storeId:N}", DateTime.UtcNow);
                Assert.True(created.IsSuccess, created.Error.Code);
                created.Value.RecordRegistration(oldFingerprint, "[]");
                db.Add(created.Value);
                await scope.ServiceProvider.GetRequiredService<ICustomersUnitOfWork>().SaveChangesAsync(ct);
            }
            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();
                Result<CreateMyStoreResponse> replay = await sender.Send(command, ct);
                Assert.True(replay.IsSuccess, replay.Error.Code);
                Assert.Equal(storeId, replay.Value.StoreId);
                Assert.Empty(replay.Value.Coverage);
                Assert.Equal(CustomerErrors.IdempotencyConflict, (await sender.Send(command with { Name = "Different" }, ct)).Error);
                Assert.Equal(StoreErrors.CustomerNotFound, (await sender.Send(command with { UserId = Guid.NewGuid() }, ct)).Error);
            }
            await using AsyncServiceScope readScope = provider.CreateAsyncScope();
            CustomersDbContext read = readScope.ServiceProvider.GetRequiredService<CustomersDbContext>();
            Assert.Equal(0, ((StoreRegistrationSqlTests.PricingStub)pricing).CoverageCalls);
            Assert.Equal(oldFingerprint, (await read.Set<Store>().AsNoTracking().SingleAsync(ct)).RegistrationFingerprint);
            Assert.Empty(await read.Set<IdempotencyRecord>().AsNoTracking().ToListAsync(ct));
            Assert.Empty(await read.Set<OutboxMessage>().AsNoTracking().ToListAsync(ct));
        }, services => services.AddSingleton(pricing).AddSingleton<IPricingCoverageApi>(pricing).AddSingleton<IMyStorePostalInquiryStore>(inquiry));
    }
}
