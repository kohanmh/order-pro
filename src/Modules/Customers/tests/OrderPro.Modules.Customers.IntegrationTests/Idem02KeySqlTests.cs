using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Customers.Commands.AdjustCustomerCredit;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCreditLedgers;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public Task Idem02Key_normalized_credit_and_receipt_share_persisted_identity() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            var customerId = Guid.NewGuid();
            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                CustomersDbContext db = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();
                Customer customer = NewCustomer(customerId);
                Assert.True(customer.SetCreditLimit(100).IsSuccess);
                db.Add(customer);
                await scope.ServiceProvider.GetRequiredService<ICustomersUnitOfWork>().SaveChangesAsync(ct);
            }

            const string canonical = "Case-Key-سلام ۱۲۳";
            var command = new AdjustCustomerCreditCommand(Guid.NewGuid(), customerId, 25m, "Fixture", "  " + canonical + " ");
            Assert.True((await SendAdjustmentInScopeAsync(provider, command, ct)).IsSuccess);
            Assert.True((await SendAdjustmentInScopeAsync(provider, command with { IdempotencyKey = canonical }, ct)).IsSuccess);
            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                // Bypass the raw-input validator only to exercise the handler's own technical contract.
                IRequestHandler<AdjustCustomerCreditCommand, Result> handler = scope.ServiceProvider.GetRequiredService<IRequestHandler<AdjustCustomerCreditCommand, Result>>();
                Result invalid = await handler.Handle(command with { IdempotencyKey = new string('x', 161) }, ct);
                Assert.Equal(CustomerErrors.IdempotencyKeyRequired, invalid.Error);
            }

            bool insensitive;
            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                CustomersDbContext db = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();
                insensitive = await db.Set<IdempotencyRecord>().AnyAsync(x => x.IdempotencyKey == "case-key-سلام ۱۲۳", ct);
                Assert.Equal(insensitive, await db.Set<CustomerCreditLedger>().AnyAsync(x => x.IdempotencyKey == "case-key-سلام ۱۲۳", ct));
            }
            if (insensitive)
            {
                Assert.True((await SendAdjustmentInScopeAsync(provider, command with { IdempotencyKey = "case-key-سلام ۱۲۳" }, ct)).IsSuccess);
            }

            await using AsyncServiceScope readScope = provider.CreateAsyncScope();
            CustomersDbContext read = readScope.ServiceProvider.GetRequiredService<CustomersDbContext>();
            IdempotencyRecord receipt = await read.Set<IdempotencyRecord>().AsNoTracking().SingleAsync(ct);
            CustomerCreditLedger ledger = await read.Set<CustomerCreditLedger>().AsNoTracking().SingleAsync(ct);
            Assert.Equal(canonical, receipt.IdempotencyKey);
            Assert.Equal(canonical, ledger.IdempotencyKey);
            Assert.Equal(ledger.Id, receipt.ResourceId);
            Assert.Equal(25m, (await read.Set<Customer>().AsNoTracking().SingleAsync(ct)).CurrentCredit);
            Assert.Empty(await read.Set<OutboxMessage>().ToListAsync(ct));
        });
}
