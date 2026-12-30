using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.GrantStoreAccess;
using OrderPro.Modules.Customers.Application.Customers.Commands.RevokeStoreAccess;
using OrderPro.Modules.Customers.Domain.Stores.StoreAccessGrants;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public Task Idem08_concurrent_store_grants_do_not_leave_an_extra_grant_after_revocation()
    {
        var gate = new GrantReadGate();
        return WithDatabaseAsync(async (provider, ct) =>
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            CancellationToken token = timeout.Token;
            (Guid customer, Guid store, _) = await SeedCustomerAndStoresAsync(provider, token);
            var user = Guid.NewGuid();
            var command = new GrantStoreAccessCommand(user, customer, store);
            gate.Armed = true;
            Task<Result> first = SendCommandAsync(provider, command, token);
            Task<Result> second = SendCommandAsync(provider, command, token);
            await Task.WhenAll(first, second);
            Assert.True((await first).IsSuccess);
            Assert.True((await second).IsSuccess);
            Assert.Equal(2, gate.Arrivals);
            gate.Armed = false;
            Guid grant = Guid.Empty;
            await VerifyCommandStateAsync(provider, async db =>
            {
                StoreAccessGrant saved = await db.Set<StoreAccessGrant>().AsNoTracking().SingleAsync(token);
                Assert.Equal((user, customer, store), (saved.UserId, saved.CustomerId, saved.StoreId));
                grant = saved.Id;
            });
            Assert.True((await SendCommandAsync(provider, new RevokeStoreAccessCommand(grant), token)).IsSuccess);
            await VerifyCommandStateAsync(provider, async db =>
                Assert.Empty(await db.Set<StoreAccessGrant>().AsNoTracking().ToListAsync(token)));
        }, services => services.AddDbContext<CustomersDbContext>(options => options.AddInterceptors(gate)));
    }

    private sealed class GrantReadGate : DbCommandInterceptor
    {
        private readonly TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int arrivals;
        public bool Armed { get; set; }
        public int Arrivals => Math.Min(Volatile.Read(ref arrivals), 2);

        public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command,
            CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
        {
            if (Armed && command.CommandText.Contains("[customers].[StoreAccessGrants]", StringComparison.Ordinal)
                && command.CommandText.Contains("EXISTS", StringComparison.OrdinalIgnoreCase))
            {
                int count = Interlocked.Increment(ref arrivals);
                if (count == 2)
                {
                    release.TrySetResult();
                }
                if (count <= 2)
                {
                    await release.Task.WaitAsync(TimeSpan.FromSeconds(15), cancellationToken);
                }
            }
            return result;
        }
    }
}
