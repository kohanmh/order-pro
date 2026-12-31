using System.Data.Common;
using Dapper;
using MediatR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Wallets;
using OrderPro.Modules.Finance.Application.Wallets.Commands.DebitWallet;
using OrderPro.Modules.Finance.Application.Wallets.Commands.OpenWallet;
using OrderPro.Modules.Finance.Application.Wallets.Commands.RefundWallet;
using OrderPro.Modules.Finance.Bootstrapper;
using OrderPro.Modules.Finance.Infrastructure.Database;

namespace OrderPro.Modules.Finance.IntegrationTests;

public sealed class WalletDebitConcurrencySqlTests
{
    [Fact]
    public async Task Wallet_overlap_preserves_the_existing_ledger_and_balance_behavior()
    {
        string? configured = Environment.GetEnvironmentVariable("ORDERPRO_FINANCE_TEST_SQLSERVER");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(configured), "Use disposable SQL Server.");
        var admin = new SqlConnectionStringBuilder(configured) { InitialCatalog = "master" };
        Assert.StartsWith("127.0.0.1,", admin.DataSource, StringComparison.Ordinal);
        string database = $"OrderProFinanceRace_{Guid.NewGuid():N}";
        var fixture = new SqlConnectionStringBuilder(admin.ConnectionString) { InitialCatalog = database };
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(35));
        CancellationToken ct = timeout.Token;
        try
        {
            using var config = new ConfigurationManager();
            config["ConnectionStrings:WriteDatabase"] = fixture.ConnectionString;
            config["ConnectionStrings:ReadDatabase"] = fixture.ConnectionString;
            var gate = new PauseFirstWalletRead();
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSingleton<IDateTimeProvider, Clock>();
            services.AddApplication([FinanceModule.ApplicationAssembly]);
            services.AddFinanceModule(config);
            services.AddDbContext<FinanceDbContext>(options => options.AddInterceptors(gate));
            await using ServiceProvider provider = services.BuildServiceProvider();
            await using (AsyncServiceScope setup = provider.CreateAsyncScope())
            {
                await setup.ServiceProvider.GetRequiredService<FinanceDbContext>().Database.MigrateAsync(ct);
            }

            var customerId = Guid.NewGuid();
            Result<WalletOperationResponse> opened = await Send(new OpenWalletCommand(customerId, 1255, "race-opening"));
            Assert.True(opened.IsSuccess, opened.Error.Code);
            await using var sql = new SqlConnection(fixture.ConnectionString);
            ValueTuple<long, byte[]> before = await State();
            var debit = new DebitWalletCommand(customerId, Guid.NewGuid(), 100, "race-debit");
            gate.Arm();
            Task<Result<WalletOperationResponse>> first = Send(debit);
            try
            {
                await gate.Paused.Task.WaitAsync(ct);
                Result<WalletOperationResponse> second = await Send(debit);
                Assert.True(second.IsSuccess, second.Error.Code);
                Assert.False(second.Value.Replayed);
                Assert.Equal(1155, second.Value.BalanceMinorUnits);
                Assert.Equal(1, await Ledger("race-debit", 100));
            }
            finally
            {
                gate.Resume.TrySetResult();
            }

            Result<WalletOperationResponse> overlapped = await first;
            Assert.True(overlapped.IsSuccess, overlapped.Error.Code);
            Assert.False(overlapped.Value.Replayed);
            Assert.Equal(1055, overlapped.Value.BalanceMinorUnits);
            Assert.Equal(2, await Ledger("race-debit", 100));
            ValueTuple<long, byte[]> afterDebits = await State();
            Assert.Equal(1055, afterDebits.Item1);
            Assert.NotEqual(before.Item2, afterDebits.Item2);

            Result<WalletOperationResponse> refunded = await Send(new RefundWalletCommand(customerId, debit.OrderId, 100, "race-refund"));
            Assert.True(refunded.IsSuccess, refunded.Error.Code);
            ValueTuple<long, byte[]> afterRefund = await State();
            Assert.Equal(1155, afterRefund.Item1);
            Assert.NotEqual(afterDebits.Item2, afterRefund.Item2);
            Assert.Equal(2, await Ledger("race-debit", 100));
            Assert.Equal(1, await Ledger("race-refund", 100));
            Assert.True((await Send(debit)).Value.Replayed);
            Assert.Equal(afterRefund.Item2, (await State()).Item2);

            async Task<T> Send<T>(IRequest<T> request)
            {
                await using AsyncServiceScope scope = provider.CreateAsyncScope();
                return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request, ct);
            }

            async Task<ValueTuple<long, byte[]>> State() => await sql.QuerySingleAsync<ValueTuple<long, byte[]>>(new CommandDefinition(
                "SELECT BalanceMinorUnits, RowVersion FROM finance.Wallets WHERE CustomerId=@customerId;",
                new { customerId }, cancellationToken: ct));

            async Task<int> Ledger(string key, long amount) => await sql.ExecuteScalarAsync<int>(new CommandDefinition("""
                SELECT COUNT(*) FROM finance.WalletLedger
                WHERE CustomerId=@customerId AND IdempotencyKey=@key AND AmountMinorUnits=@amount;
                """, new { customerId, key, amount }, cancellationToken: ct));
        }
        finally
        {
            using var pooled = new SqlConnection(fixture.ConnectionString);
            SqlConnection.ClearPool(pooled);
            await using var master = new SqlConnection(admin.ConnectionString);
            await master.ExecuteAsync($"""
                IF DB_ID(N'{database}') IS NOT NULL
                BEGIN
                    ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                    DROP DATABASE [{database}];
                END;
                """);
        }
    }

    private sealed class PauseFirstWalletRead : DbCommandInterceptor
    {
        private int _armed;
        public TaskCompletionSource Paused { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Resume { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public void Arm() => Volatile.Write(ref _armed, 1);

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("FROM [finance].[Wallets]", StringComparison.Ordinal)
                && Interlocked.Exchange(ref _armed, 0) == 1)
            {
                Paused.TrySetResult();
                await Resume.Task.WaitAsync(cancellationToken);
            }
            return result;
        }
    }

    private sealed class Clock : IDateTimeProvider
    {
        public DateTime Now => UtcNow;
        public DateTime UtcNow => DateTime.UtcNow;
    }
}
