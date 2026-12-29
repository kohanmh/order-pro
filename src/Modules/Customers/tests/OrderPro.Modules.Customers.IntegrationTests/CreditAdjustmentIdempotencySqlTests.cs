using OrderPro.Modules.Customers.Infrastructure.Database.Commands;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.AdjustCustomerCredit;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCreditLedgers;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public Task Credit_adjustment_replays_only_the_same_effective_target_and_operation() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            await using AsyncServiceScope owner = provider.CreateAsyncScope();
            CustomersDbContext db = owner.ServiceProvider.GetRequiredService<CustomersDbContext>();
            Customer customer = NewCustomer(Guid.NewGuid());
            Assert.True(customer.SetCreditLimit(100).IsSuccess);
            db.Set<Customer>().Add(customer);
            await new CustomersUnitOfWork(db).SaveChangesAsync(ct);

            var request = new AdjustCustomerCreditCommand(Guid.NewGuid(), customer.Id, 25m, "Fixture adjustment", Guid.NewGuid().ToString("N"));
            Result[] outcomes = await Task.WhenAll(
                SendAdjustmentInScopeAsync(provider, request, ct),
                SendAdjustmentInScopeAsync(provider, request with { TargetBalance = 35m }, ct));
            Assert.Single(outcomes, outcome => outcome.IsSuccess);
            Assert.Equal(CustomerErrors.CreditIdempotencyConflict, Assert.Single(outcomes, outcome => outcome.IsFailure).Error);

            CustomerCreditLedger applied = await db.Set<CustomerCreditLedger>().AsNoTracking()
                .SingleAsync(row => row.IdempotencyKey == request.IdempotencyKey, ct);
            Result replay = await SendAdjustmentInScopeAsync(provider, request with { TargetBalance = applied.BalanceAfter + 0.001m }, ct);
            Assert.True(replay.IsSuccess);
            Result mismatch = await SendAdjustmentInScopeAsync(provider, request with { TargetBalance = applied.BalanceAfter, Description = "Different" }, ct);
            Assert.Equal(CustomerErrors.CreditIdempotencyConflict, mismatch.Error);
            Assert.Equal(1, await db.Set<CustomerCreditLedger>().CountAsync(ct));

            await using AsyncServiceScope readback = provider.CreateAsyncScope();
            ICustomerCommandRepository customers = readback.ServiceProvider.GetRequiredService<ICustomerCommandRepository>();
            Customer saved = Assert.IsType<Customer>(await customers.GetWithCreditAsync(customer.Id, ct));
            Assert.Equal(applied.Id, Assert.Single(saved.CreditLedgers).Id);
            Assert.Equal(applied.BalanceAfter, saved.CurrentCredit);
            Assert.Null(await customers.GetWithCreditAsync(Guid.NewGuid(), ct));
        });

    private static async Task<Result> SendAdjustmentInScopeAsync(ServiceProvider provider, AdjustCustomerCreditCommand request, CancellationToken ct)
    {
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request, ct);
    }
}
