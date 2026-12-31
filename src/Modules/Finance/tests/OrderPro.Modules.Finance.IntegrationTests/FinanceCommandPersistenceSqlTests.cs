using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dapper;
using MediatR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Finance.Application.Capabilities.Queries.GetServiceCapabilities;
using OrderPro.Modules.Finance.Application.CreditNotes;
using OrderPro.Modules.Finance.Application.CreditNotes.Commands.IssueCreditNote;
using OrderPro.Modules.Finance.Application.CreditNotes.Commands.VoidCreditNote;
using OrderPro.Modules.Finance.Application.CreditNotes.Queries.GetCreditNotes;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.Modules.Finance.Application.Abstractions.Concurrency;
using OrderPro.Modules.Finance.Application.Credits;
using OrderPro.Modules.Finance.Application.Credits.Commands.OpenCreditAccount;
using OrderPro.Modules.Finance.Application.Credits.Commands.ReserveCredit;
using OrderPro.Modules.Finance.Application.Credits.Queries.GetCreditAccount;
using OrderPro.Modules.Finance.Application.Credits.Queries.GetCreditAccountById;
using OrderPro.Modules.Finance.Application.Credits.Queries.GetCreditAccounts;
using OrderPro.Modules.Finance.Application.Credits.Queries.GetCreditLedger;
using OrderPro.Modules.Finance.Application.Credits.Queries.GetCreditReservations;
using OrderPro.Modules.Finance.Application.Credits.Queries.GetMobileCredit;
using OrderPro.Modules.Finance.Application.Invoices;
using OrderPro.Modules.Finance.Application.Invoices.Commands.IssueInvoice;
using OrderPro.Modules.Finance.Application.Invoices.Commands.RecordPayment;
using OrderPro.Modules.Finance.Application.Invoices.Commands.ReversePayment;
using OrderPro.Modules.Finance.Application.Invoices.Commands.VoidInvoice;
using OrderPro.Modules.Finance.Application.Invoices.Queries.GetInvoice;
using OrderPro.Modules.Finance.Application.Invoices.Queries.GetInvoices;
using OrderPro.Modules.Finance.Application.Invoices.Queries.GetPayment;
using OrderPro.Modules.Finance.Application.Invoices.Queries.GetPayments;
using OrderPro.Modules.Finance.Application.Reconciliation.Commands.StartReconciliationRun;
using OrderPro.Modules.Finance.Application.Reconciliation.Commands.AssignReconciliationIssue;
using OrderPro.Modules.Finance.Application.Reconciliation.Queries.ExportReconciliationRun;
using OrderPro.Modules.Finance.Application.Reconciliation.Queries.GetReconciliationRun;
using OrderPro.Modules.Finance.Application.Reconciliation.Queries.GetReconciliationRuns;
using OrderPro.Modules.Finance.Application.Reconciliation.Queries.ReconcileFinance;
using OrderPro.Modules.Finance.Application.Wallets;
using OrderPro.Modules.Finance.Application.Wallets.Commands.BulkReviewWalletTopUps;
using OrderPro.Modules.Finance.Application.Wallets.Commands.DebitWallet;
using OrderPro.Modules.Finance.Application.Wallets.Commands.RefundWallet;
using OrderPro.Modules.Finance.Application.Wallets.Commands.OpenWallet;
using OrderPro.Modules.Finance.Application.Wallets.Commands.SubmitWalletTopUp;
using OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletById;
using OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletLedger;
using OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletPortal;
using OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletReceiptByPath;
using OrderPro.Modules.Finance.Application.Wallets.Queries.GetWallets;
using OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletTopUps;
using OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletTopUpReceipt;
using OrderPro.Modules.Finance.Bootstrapper;
using OrderPro.Modules.Finance.Domain.Wallets;
using OrderPro.Modules.Finance.Domain.WalletLedgers;
using OrderPro.Modules.Finance.Infrastructure.Database;
using OrderPro.Modules.Finance.PublicApi;

namespace OrderPro.Modules.Finance.IntegrationTests;

public sealed class FinanceCommandPersistenceSqlTests
{
    private static readonly Guid DeniedActor = Guid.Parse("09a02708-7efa-4eaa-9a8a-7b20e86f2d72");

    [Fact]
    public async Task Finance_commands_commit_and_replay_and_queries_use_a_separate_read_account()
    {
        string? configured = Environment.GetEnvironmentVariable("ORDERPRO_FINANCE_TEST_SQLSERVER");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(configured), "Set the dedicated SQL Server fixture connection.");
        var admin = new SqlConnectionStringBuilder(configured) { InitialCatalog = "master" };
        Assert.StartsWith("127.0.0.1,", admin.DataSource, StringComparison.Ordinal);
        string database = $"OrderProFinance_{Guid.NewGuid():N}";
        var fixture = new SqlConnectionStringBuilder(admin.ConnectionString) { InitialCatalog = database };
        string readLogin = $"finance_read_{Guid.NewGuid():N}";
        string readPassword = $"FinanceFixture!{Guid.NewGuid():N}";
        var readOnly = new SqlConnectionStringBuilder(fixture.ConnectionString) { UserID = readLogin, Password = readPassword };
        CancellationToken token = TestContext.Current.CancellationToken;
        try
        {
            using var configuration = new ConfigurationManager();
            configuration["ConnectionStrings:WriteDatabase"] = fixture.ConnectionString;
            configuration["ConnectionStrings:ReadDatabase"] = readOnly.ConnectionString;
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSingleton<IDateTimeProvider, TestClock>();
            services.AddSingleton(DispatchProxy.Create<ICustomerStoreAccessApi, UnexpectedCustomerLookup>());
            services.AddSingleton(DispatchProxy.Create<ICustomerDirectoryApi, UnexpectedCustomerLookup>());

            services.AddApplication([FinanceModule.ApplicationAssembly]);
            services.AddFinanceModule(configuration);
            await using ServiceProvider provider = services.BuildServiceProvider();
            await using (AsyncServiceScope setup = provider.CreateAsyncScope())
            {
                FinanceDbContext db = setup.ServiceProvider.GetRequiredService<FinanceDbContext>();
                const string legacyMigration = "20261129053759_AddRetryAndDeadLetterFieldsToOutboxInbox";
                IMigrator migrator = db.GetService<IMigrator>();
                await migrator.MigrateAsync(legacyMigration, token);
                await using var legacy = new SqlConnection(fixture.ConnectionString);
                var legacyReceipt = new { Id = Guid.NewGuid(), ResourceId = Guid.NewGuid(), Hash = new string('a', 64) };
                await legacy.ExecuteAsync(new CommandDefinition("""
                    INSERT finance.FinanceMutationReceipts (Id, Operation, IdempotencyKey, Fingerprint, ResourceId, CreatedAtUtc)
                    VALUES (@Id, N'void_invoice', N'cutover-proof', @Hash, @ResourceId, '2026-01-02T03:04:05');
                    INSERT finance.OutboxMessages (Id, Type, Content, OccurredOnUtc)
                    VALUES (NEWID(), N'FinanceFixture', N'{}', SYSUTCDATETIME());
                    """, legacyReceipt, cancellationToken: token));
                SqlException pending = await Assert.ThrowsAsync<SqlException>(() => migrator.MigrateAsync(cancellationToken: token));
                Assert.Equal(51301, pending.Number);
                await legacy.ExecuteAsync(new CommandDefinition(
                    "UPDATE finance.OutboxMessages SET ProcessedOnUtc=SYSUTCDATETIME() WHERE Type=N'FinanceFixture';",
                    cancellationToken: token));
                await migrator.MigrateAsync(cancellationToken: token);
                Assert.Equal(1, await legacy.ExecuteScalarAsync<int>(new CommandDefinition("""
                    SELECT COUNT(*) FROM finance.IdempotencyRecords
                    WHERE Id=@Id AND OperationName=N'void_invoice' AND ScopeKey=N'global' AND IdempotencyKey=N'cutover-proof'
                      AND Fingerprint=@Hash AND ResourceId=@ResourceId AND ResultVersion=1
                      AND CreatedAtUtc='2026-01-02T03:04:05' AND CompletedAtUtc=CreatedAtUtc;
                    """, legacyReceipt, cancellationToken: token)));
                await migrator.MigrateAsync(legacyMigration, token);
                Assert.Equal(1, await legacy.ExecuteScalarAsync<int>(new CommandDefinition("""
                    SELECT COUNT(*) FROM finance.FinanceMutationReceipts WHERE Id=@Id AND Fingerprint=@Hash AND ResourceId=@ResourceId;
                    """, legacyReceipt, cancellationToken: token)));
                await db.Database.MigrateAsync(token);
                Assert.False(db.Database.HasPendingModelChanges());
                Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
            }
            await using (var master = new SqlConnection(admin.ConnectionString))
            {
                await master.ExecuteAsync(new CommandDefinition(
                    $"CREATE LOGIN [{readLogin}] WITH PASSWORD=N'{readPassword}';", cancellationToken: token));
            }
            await using (var databaseSetup = new SqlConnection(fixture.ConnectionString))
            {
                await databaseSetup.ExecuteAsync(new CommandDefinition($"""
                    CREATE USER [{readLogin}] FOR LOGIN [{readLogin}];
                    GRANT SELECT ON SCHEMA::finance TO [{readLogin}];
                    DENY INSERT, UPDATE, DELETE ON SCHEMA::finance TO [{readLogin}];
                    """, cancellationToken: token));
            }

            var command = new OpenWalletCommand(Guid.NewGuid(), 1255, "finance-wallet-opening");
            Result<WalletOperationResponse> first = await Send(command);
            Assert.True(first.IsSuccess, first.Error.Code);
            Assert.True((await Send(command)).IsSuccess);
            Assert.True((await Send(command with { OpeningBalanceMinorUnits = 1256 })).IsFailure);

            var rolledBack = Guid.NewGuid();
            var rejected = Error.Conflict("fixture.rollback", "Fixture rejected the write.");
            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                IWalletCommandRepository wallets = scope.ServiceProvider.GetRequiredService<IWalletCommandRepository>();
                IUnitOfWork uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                Result result = await uow.ExecuteSerializableAsync(_ =>
                {
                    wallets.Add(Wallet.Open(rolledBack, 900).Value);
                    return Task.FromResult(Result.Failure(rejected));
                }, rejected, rejected, token);
                Assert.Equal(rejected, result.Error);
            }

            await using var sql = new SqlConnection(fixture.ConnectionString);
            Assert.Equal(1, await sql.QuerySingleAsync<int>(new CommandDefinition(
                "SELECT COUNT(*) FROM finance.Wallets WHERE CustomerId=@CustomerId;",
                new { command.CustomerId }, cancellationToken: token)));
            Assert.Equal(1, await sql.QuerySingleAsync<int>(new CommandDefinition(
                "SELECT COUNT(*) FROM finance.WalletLedger WHERE CustomerId=@CustomerId AND AmountMinorUnits=1255;",
                new { command.CustomerId }, cancellationToken: token)));
            Assert.Equal(0, await sql.QuerySingleAsync<int>(new CommandDefinition(
                "SELECT COUNT(*) FROM finance.Wallets WHERE CustomerId=@rolledBack;",
                new { rolledBack }, cancellationToken: token)));

            var topUp = new SubmitWalletTopUpCommand(Guid.NewGuid(), command.CustomerId, 400, "bank-fixture",
                "wallet_receipts/fixture.png", "fixture", "fixture-topup");
            Result<WalletTopUpResponse> submitted = await Send(topUp);
            Assert.True(submitted.IsSuccess, submitted.Error.Code);
            Assert.True((await Send(topUp)).Value.Replayed);
            Assert.True((await Send(topUp with { ActorId = Guid.NewGuid() })).IsFailure);
            Assert.True((await Send(topUp with { AmountMinorUnits = 401 })).IsFailure);
            Assert.Equal(1, await sql.QuerySingleAsync<int>(new CommandDefinition(
                "SELECT COUNT(*) FROM finance.WalletTopUpRequests WHERE IdempotencyKey=N'fixture-topup' AND AmountMinorUnits=400;",
                cancellationToken: token)));
            Assert.Equal(1255, await sql.QuerySingleAsync<long>(new CommandDefinition(
                "SELECT BalanceMinorUnits FROM finance.Wallets WHERE CustomerId=@CustomerId;",
                new { command.CustomerId }, cancellationToken: token)));
            var debit = new DebitWalletCommand(command.CustomerId, Guid.NewGuid(), 100, "fixture-debit");
            Result<WalletOperationResponse> debited = await Send(debit);
            Assert.True(debited.IsSuccess, debited.Error.Code);
            Assert.True((await Send(debit)).Value.Replayed);
            Assert.True((await Send(debit with { AmountMinorUnits = 101 })).IsFailure);
            Result<WalletOperationResponse> refund = await Send(new RefundWalletCommand(
                debit.CustomerId, debit.OrderId, 100, "fixture-refund"));
            Assert.True(refund.IsSuccess, refund.Error.Code);
            Assert.Equal(1255, await sql.QuerySingleAsync<long>(new CommandDefinition(
                "SELECT BalanceMinorUnits FROM finance.Wallets WHERE CustomerId=@CustomerId;",
                new { command.CustomerId }, cancellationToken: token)));
            Assert.Equal(2, await sql.QuerySingleAsync<int>(new CommandDefinition("""
                SELECT COUNT(*) FROM finance.WalletLedger WHERE IdempotencyKey IN (N'fixture-debit', N'fixture-refund');
                """, cancellationToken: token)));
            Assert.Equal(1255, (await Send(new GetWalletByIdQuery(first.Value.WalletId))).Value.BalanceMinorUnits);
            PaginatedResult<WalletLedgerResponse> walletLedger = (await Send(new GetWalletLedgerQuery(command.CustomerId))).Value;
            Guid[] persistedLedgerIds = [.. await sql.QueryAsync<Guid>(new CommandDefinition(
                "SELECT Id FROM finance.WalletLedger WHERE CustomerId=@CustomerId;", new { command.CustomerId }, cancellationToken: token))];
            Assert.Equal(persistedLedgerIds.Length, walletLedger.TotalCount);
            Assert.Equal(persistedLedgerIds.Order(), walletLedger.Items.Select(entry => entry.Id).Order());
            PaginatedResult<WalletTopUpResponse> topUps = (await Send(new GetWalletTopUpsQuery(null))).Value;
            Assert.Equal(1, topUps.TotalCount);
            Assert.Equal(submitted.Value.Id, Assert.Single(topUps.Items).Id);
            Assert.Empty((await Send(new GetWalletTopUpsQuery("Approved"))).Value.Items);
            PaginatedResult<WalletAdminResponse> walletList = (await Send(new GetWalletsQuery(1, 20, CustomerId: command.CustomerId))).Value;
            Assert.Equal(1, walletList.TotalCount);
            Assert.Equal(first.Value.WalletId, Assert.Single(walletList.Items).Id);
            Assert.Equal(first.Value.WalletId, (await Send(new GetWalletPortalQuery(command.CustomerId, topUp.ActorId, true))).Value.WalletId);
            WalletReceiptResponse receipt = (await Send(new GetWalletTopUpReceiptQuery(submitted.Value.Id, topUp.ActorId, false))).Value;
            Assert.Equal("wallet_receipts/fixture.png", receipt.ObjectKey);
            Assert.Equal(receipt, (await Send(new GetWalletReceiptByPathQuery("/wallet_receipts/fixture.png", topUp.ActorId, false))).Value);
            Assert.True((await Send(new GetWalletTopUpReceiptQuery(submitted.Value.Id, DeniedActor, false))).IsFailure);
            Assert.True((await Send(new GetWalletReceiptByPathQuery("wallet_receipts/absent.png", topUp.ActorId, false))).IsFailure);
            string persistedTopUpVersion = Convert.ToBase64String(await sql.QuerySingleAsync<byte[]>(new CommandDefinition(
                "SELECT RowVersion FROM finance.WalletTopUpRequests WHERE Id=@Id;", new { submitted.Value.Id }, cancellationToken: token)));
            var bulk = new BulkReviewWalletTopUpsCommand(Guid.NewGuid(), true, "fixture approved", "fixture-bulk",
                [new(submitted.Value.Id, persistedTopUpVersion), new(Guid.NewGuid(), persistedTopUpVersion)]);
            Result<BulkReviewWalletTopUpsResponse> bulkResult = await Send(bulk);
            Assert.True(bulkResult.IsSuccess, bulkResult.Error.Code);
            BulkReviewWalletTopUpsResponse firstBulk = bulkResult.Value;
            Assert.Equal((1, 0, 1), (firstBulk.Success, firstBulk.Skipped, firstBulk.Failed));
            BulkReviewWalletTopUpsResponse replayBulk = (await Send(bulk)).Value;
            Assert.Equal((0, 1, 1), (replayBulk.Success, replayBulk.Skipped, replayBulk.Failed));
            Assert.Equal(1, await sql.ExecuteScalarAsync<int>(new CommandDefinition("""
                SELECT COUNT(*) FROM finance.WalletTopUpRequests WHERE Id=@Id AND ReviewIdempotencyKey=N'fixture-bulk:0001';
                """, new { submitted.Value.Id }, cancellationToken: token)));
            Assert.Equal(1655, await sql.QuerySingleAsync<long>(new CommandDefinition(
                "SELECT BalanceMinorUnits FROM finance.Wallets WHERE CustomerId=@CustomerId;",
                new { command.CustomerId }, cancellationToken: token)));
            WalletPortalResponse updatedWallet = (await Send(new GetWalletPortalQuery(command.CustomerId, topUp.ActorId, true))).Value;
            Assert.Equal(1655, updatedWallet.BalanceMinorUnits);
            Guid topUpTransactionId = await sql.QuerySingleAsync<Guid>(new CommandDefinition(
                "SELECT Id FROM finance.WalletTransactions WHERE WalletId=@WalletId AND AmountMinorUnits=400;",
                new { first.Value.WalletId }, cancellationToken: token));
            Assert.Contains(updatedWallet.Transactions, transaction => transaction.Id == topUpTransactionId && transaction.BalanceAfterMinorUnits == 1655);
            Assert.Equal("Approved", Assert.Single(updatedWallet.TopUps).Status);

            var productId = Guid.NewGuid();
            Result<InvoiceOperationResponse> invoice = await Send(new IssueInvoiceCommand(
                command.CustomerId, Guid.NewGuid(), "IRR", [new(productId, 1, 1800)], "fixture-invoice"));
            Assert.True(invoice.IsSuccess, invoice.Error.Code);
            var paymentCommand = new RecordPaymentCommand(invoice.Value.InvoiceId, 750, "bank", "fixture-bank-reference", "fixture-payment");
            Result<InvoiceOperationResponse> payment = await Send(paymentCommand);
            Assert.True(payment.IsSuccess, payment.Error.Code);
            Assert.True((await Send(paymentCommand)).IsSuccess);
            Result<FinancePageResponse<PaymentResponse>> page = await Send(new GetPaymentsQuery(invoice.Value.InvoiceId, null, null, 20, "fixture-bank-reference"));
            Assert.True(page.IsSuccess, page.Error.Code);
            PaymentResponse row = Assert.Single(page.Value.Items);
            Assert.Equal(750, row.AmountMinorUnits);
            Assert.Equal(row, (await Send(new GetPaymentQuery(row.Id))).Value);
            Assert.True((await Send(new GetPaymentQuery(Guid.NewGuid()))).IsFailure);
            var reverse = new ReversePaymentCommand(invoice.Value.InvoiceId, row.Id, 250, "fixture reversal", "fixture-reversal");
            Result<InvoiceOperationResponse> reversal = await Send(reverse);
            Assert.True(reversal.IsSuccess, reversal.Error.Code);
            Assert.True((await Send(reverse)).IsSuccess);
            Assert.True((await Send(reverse with { AmountMinorUnits = 255 })).IsFailure);
            Assert.Equal(500, await sql.QuerySingleAsync<long>(new CommandDefinition(
                "SELECT PaidMinorUnits FROM finance.Invoices WHERE Id=@id;",
                new { id = invoice.Value.InvoiceId }, cancellationToken: token)));
            Assert.Equal(1, await sql.QuerySingleAsync<int>(new CommandDefinition(
                "SELECT COUNT(*) FROM finance.PaymentLedger WHERE ParentPaymentId=@id AND Type=N'Reversal';",
                new { id = row.Id }, cancellationToken: token)));
            Result<InvoiceResponse> invoiceRead = await Send(new GetInvoiceQuery(invoice.Value.InvoiceId));
            Assert.True(invoiceRead.IsSuccess, invoiceRead.Error.Code);
            Assert.Equal(500, invoiceRead.Value.PaidMinorUnits);
            Assert.Equal(productId, Assert.Single(invoiceRead.Value.Lines).ProductId);
            Assert.Contains(invoiceRead.Value.Payments, entry => entry.ParentPaymentId == row.Id && entry.AmountMinorUnits == 250);
            Assert.True((await Send(new GetInvoiceQuery(Guid.NewGuid()))).IsFailure);
            Assert.Equal(invoice.Value.InvoiceId, Assert.Single(
                (await Send(new GetInvoicesQuery(command.CustomerId, null, null, 20))).Value.Items).Id);
            Assert.Equal(1, await sql.QuerySingleAsync<int>(new CommandDefinition(
                "SELECT COUNT(*) FROM finance.OutboxMessages WHERE EventKind=0 AND Type LIKE N'%.InvoiceIssuedDomainEvent';",
                cancellationToken: token)));

            Result<InvoiceOperationResponse> unpaid = await Send(new IssueInvoiceCommand(
                command.CustomerId, Guid.NewGuid(), "IRR", [new(Guid.NewGuid(), 1, 1800)], "fixture-unpaid"));
            Assert.True(unpaid.IsSuccess, unpaid.Error.Code);
            Guid voidId = unpaid.Value.InvoiceId;
            async Task<byte[]> InvoiceVersion() => await sql.QuerySingleAsync<byte[]>(new CommandDefinition(
                "SELECT RowVersion FROM finance.Invoices WHERE Id=@voidId;", new { voidId }, cancellationToken: token));
            var voidInvoice = new VoidInvoiceCommand(voidId, Guid.NewGuid(), "fixture void",
                Convert.ToBase64String(await InvoiceVersion()), "fixture-void");
            Result<InvoiceResponse>[] voids = await Task.WhenAll(Send(voidInvoice), Send(voidInvoice));
            Assert.All(voids, result =>
            {
                Assert.True(result.IsSuccess, result.Error.Code);
                Assert.Equal(voidId, result.Value.Id);
            });
            byte[] voidedVersion = await InvoiceVersion();
            string historical = Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
            {
                id = voidId,
                voidInvoice.Reason,
                voidInvoice.RowVersion
            })));
            Assert.Equal(1, await sql.ExecuteAsync(new CommandDefinition("""
                UPDATE finance.IdempotencyRecords SET Fingerprint=@historical
                WHERE OperationName=N'void_invoice' AND ScopeKey=N'global' AND IdempotencyKey=N'fixture-void'
                  AND Fingerprint LIKE N'v2:%' AND ResourceId=@voidId AND CompletedAtUtc IS NOT NULL;
                """, new { historical, voidId }, cancellationToken: token)));
            Assert.Equal(voidId, (await Send(voidInvoice)).Value.Id);
            Assert.True((await Send(voidInvoice with { Reason = "different" })).IsFailure);
            Assert.Equal(voidedVersion, await InvoiceVersion());
            string documentStatus = await sql.QuerySingleAsync<string>(new CommandDefinition(
                "SELECT DocumentStatus FROM finance.Invoices WHERE Id=@voidId;", new { voidId }, cancellationToken: token));
            Assert.Equal("Void", documentStatus);
            Assert.Equal(documentStatus, (await Send(new GetInvoiceQuery(voidId))).Value.DocumentStatus);
            VoidInvoiceCommand rejectedVoid = voidInvoice with { InvoiceId = Guid.NewGuid(), IdempotencyKey = "rolled-back-void" };
            Assert.True((await Send(rejectedVoid)).IsFailure);
            Assert.Equal(0, await sql.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(*) FROM finance.IdempotencyRecords WHERE IdempotencyKey=N'rolled-back-void';", cancellationToken: token)));

            var issueNote = new IssueCreditNoteCommand(invoice.Value.InvoiceId, Guid.NewGuid(), "fixture credit",
                [new(productId, 1)], "fixture-note", Guid.NewGuid());
            Result<CreditNoteResponse> note = await Send(issueNote);
            Assert.True(note.IsSuccess, note.Error.Code);
            Guid noteId = note.Value.Id;
            await UseHistoricalReceipt("issue_credit_note", issueNote.IdempotencyKey, noteId, new
            {
                invoiceId = issueNote.InvoiceId,
                issueNote.ReturnRequestId,
                issueNote.Reason,
                Lines = issueNote.Lines.ToArray()
            });
            Assert.Equal(noteId, (await Send(issueNote)).Value.Id);
            Assert.True((await Send(issueNote with { Reason = "different" })).IsFailure);
            Assert.Equal(1, await sql.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(*) FROM finance.CreditNoteLines WHERE CreditNoteId=@noteId;", new { noteId }, cancellationToken: token)));
            string noteVersion = Convert.ToBase64String(await sql.QuerySingleAsync<byte[]>(new CommandDefinition(
                "SELECT RowVersion FROM finance.CreditNotes WHERE Id=@noteId;", new { noteId }, cancellationToken: token)));
            var voidNote = new VoidCreditNoteCommand(noteId, Guid.NewGuid(), "fixture void credit", noteVersion, "fixture-void-note");
            Result<CreditNoteResponse> voidedNote = await Send(voidNote);
            Assert.True(voidedNote.IsSuccess, voidedNote.Error.Code);
            await UseHistoricalReceipt("void_credit_note", voidNote.IdempotencyKey, noteId, new
            {
                id = noteId,
                voidNote.Reason,
                voidNote.RowVersion
            });
            Assert.Equal(noteId, (await Send(voidNote)).Value.Id);
            Assert.True((await Send(voidNote with { Reason = "different" })).IsFailure);
            PaginatedResult<CreditNoteResponse> notes = (await Send(new GetCreditNotesQuery(issueNote.InvoiceId))).Value;
            Assert.Equal(1, notes.TotalCount);
            CreditNoteResponse noteRead = Assert.Single(notes.Items);
            Assert.Equal(noteId, noteRead.Id);
            Assert.Equal(await sql.QuerySingleAsync<string>(new CommandDefinition(
                "SELECT Status FROM finance.CreditNotes WHERE Id=@noteId;", new { noteId }, cancellationToken: token)), noteRead.Status);
            Assert.Equal(0, await sql.ExecuteScalarAsync<long>(new CommandDefinition(
                "SELECT CreditedMinorUnits FROM finance.Invoices WHERE Id=@id;", new { id = issueNote.InvoiceId }, cancellationToken: token)));
            const string reference = "legacy-payment-fixture";
            string derivedKey = "legacy-payment:" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(reference)));
            var legacyPayment = new RecordPaymentCommand(invoice.Value.InvoiceId, 20, "bank", $" {reference} ", "");
            Assert.True((await Send(legacyPayment)).IsFailure);
            await using (AsyncServiceScope legacyScope = provider.CreateAsyncScope())
            {
                IRequestHandler<RecordPaymentCommand, Result<InvoiceOperationResponse>> legacyHandler = legacyScope.ServiceProvider
                    .GetRequiredService<IRequestHandler<RecordPaymentCommand, Result<InvoiceOperationResponse>>>();
                Result<InvoiceOperationResponse> legacyRecorded = await legacyHandler.Handle(legacyPayment, token);
                Assert.True(legacyRecorded.IsSuccess, legacyRecorded.Error.Code);
            }
            Assert.True((await Send(legacyPayment with { Reference = reference, IdempotencyKey = $" {derivedKey} " })).Value.Replayed);
            Assert.True((await Send(legacyPayment with { IdempotencyKey = derivedKey, AmountMinorUnits = 21 })).IsFailure);
            Assert.Equal(1, await sql.ExecuteScalarAsync<int>(new CommandDefinition("""
                SELECT COUNT(*) FROM finance.PaymentLedger WHERE InvoiceId=@InvoiceId AND IdempotencyKey=@derivedKey
                  AND ParentPaymentId IS NULL AND Type=N'Payment' AND AmountMinorUnits=20;
                """, new { legacyPayment.InvoiceId, derivedKey }, cancellationToken: token)));
            Assert.Equal(520, await sql.ExecuteScalarAsync<long>(new CommandDefinition(
                "SELECT PaidMinorUnits FROM finance.Invoices WHERE Id=@InvoiceId;", new { legacyPayment.InvoiceId }, cancellationToken: token)));

            Result<CreditOperationResponse> openedCredit = await Send(new OpenCreditAccountCommand(command.CustomerId, 2500, "fixture-credit-open"));
            Assert.True(openedCredit.IsSuccess, openedCredit.Error.Code);
            var orderId = Guid.NewGuid();
            var reserve = new ReserveCreditCommand(command.CustomerId, orderId, 650, "fixture-credit-reserve");
            Result<CreditOperationResponse> credit = await Send(reserve);
            Assert.True(credit.IsSuccess, credit.Error.Code);
            Assert.True((await Send(reserve)).Value.Replayed);
            Result<FinancePageResponse<CreditLedgerResponse>> ledger = await Send(new GetCreditLedgerQuery(command.CustomerId, null, 20, orderId.ToString("D")));
            Assert.Equal(650, Assert.Single(ledger.Value.Items).AmountMinorUnits);
            Result<FinancePageResponse<CreditReservationResponse>> reservations = await Send(
                new GetCreditReservationsQuery(openedCredit.Value.AccountId, null, null, 20, orderId.ToString("D")));
            Assert.Equal(credit.Value.ReservationId, Assert.Single(reservations.Value.Items).Id);
            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                IFinanceApi portal = scope.ServiceProvider.GetRequiredService<IFinanceApi>();
                Assert.Equal(first.Value.WalletId, (await portal.GetWalletAsync(command.CustomerId, topUp.ActorId, token)).Value.WalletId);
                Assert.Equal(openedCredit.Value.AccountId,
                    (await portal.GetCreditAccountAsync(command.CustomerId, topUp.ActorId, token)).Value.Id);
                Assert.True((await portal.GetWalletAsync(command.CustomerId, DeniedActor, token)).IsFailure);
                Assert.True((await portal.GetCreditAccountAsync(command.CustomerId, DeniedActor, token)).IsFailure);
            }

            Guid ledgerId = await sql.QuerySingleAsync<Guid>(new CommandDefinition(
                "SELECT Id FROM finance.WalletLedger WHERE CustomerId=@CustomerId AND IdempotencyKey=N'fixture-debit';",
                new { command.CustomerId }, cancellationToken: token));
            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                IWalletLedgerCommandRepository ledgers = scope.ServiceProvider.GetRequiredService<IWalletLedgerCommandRepository>();
                WalletLedger persisted = Assert.IsType<WalletLedger>(await ledgers.GetByIdAsync(ledgerId, token));
                ledgers.Delete(persisted);
                IUnitOfWork unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                await Assert.ThrowsAsync<InvalidOperationException>(() => unitOfWork.SaveChangesAsync(token));
            }
            Assert.Equal(1, await sql.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(*) FROM finance.WalletLedger WHERE Id=@ledgerId;", new { ledgerId }, cancellationToken: token)));
            Assert.Equal(openedCredit.Value.AccountId, (await Send(new GetCreditAccountByIdQuery(openedCredit.Value.AccountId))).Value.Id);
            Assert.Equal(openedCredit.Value.AccountId, (await Send(new GetCreditAccountQuery(command.CustomerId, topUp.ActorId))).Value.Id);
            Assert.Equal(openedCredit.Value.AccountId, (await Send(new GetMobileCreditQuery(command.CustomerId, topUp.ActorId))).Value.Id);
            Assert.Equal(openedCredit.Value.AccountId, Assert.Single((await Send(
                new GetCreditAccountsQuery(command.CustomerId, null, 20))).Value.Items).Id);
            // Seed a stale cached balance in the disposable database to exercise persisted issue mappings.
            Guid walletId = first.Value.WalletId;
            Assert.Equal(1, await sql.ExecuteAsync(new CommandDefinition(
                "UPDATE finance.Wallets SET BalanceMinorUnits=BalanceMinorUnits+7 WHERE Id=@walletId;",
                new { walletId }, cancellationToken: token)));
            FinanceReconciliationResponse scan = (await Send(new ReconcileFinanceQuery())).Value;
            Assert.Equal(2, scan.InvoicesChecked);
            ReconciliationIssueResponse drift = Assert.Single(scan.Issues, issue => issue.ResourceId == walletId);
            Assert.Equal((1662L, 1655L, 7L), (drift.CachedMinorUnits, drift.LedgerMinorUnits, drift.DifferenceMinorUnits));
            Result<ReconciliationRunResponse> reconciliation = await Send(new StartReconciliationRunCommand(Guid.NewGuid()));
            Assert.True(reconciliation.IsSuccess, reconciliation.Error.Code);
            Guid runId = reconciliation.Value.Id;
            Guid issueId = await sql.QuerySingleAsync<Guid>(new CommandDefinition(
                "SELECT Id FROM finance.ReconciliationIssues WHERE RunId=@runId AND ResourceId=@walletId;",
                new { runId, walletId }, cancellationToken: token));
            ReconciliationRunDetailResponse detail = (await Send(new GetReconciliationRunQuery(runId))).Value;
            ReconciliationIssueDetailResponse issue = Assert.Single(detail.Issues, row => row.Id == issueId);
            Assert.Equal(7, issue.DifferenceMinorUnits);
            var assignee = Guid.NewGuid();
            Assert.True((await Send(new AssignReconciliationIssueCommand(issueId, assignee, issue.RowVersion))).IsSuccess);
            Assert.Equal(assignee, await sql.QuerySingleAsync<Guid>(new CommandDefinition(
                "SELECT AssignedTo FROM finance.ReconciliationIssues WHERE Id=@issueId;", new { issueId }, cancellationToken: token)));
            Assert.Equal(assignee, Assert.Single((await Send(new GetReconciliationRunQuery(runId))).Value.Issues, row => row.Id == issueId).AssignedTo);
            PaginatedResult<ReconciliationRunResponse> runs = (await Send(new GetReconciliationRunsQuery(1, 20))).Value;
            Assert.Equal(1, runs.TotalCount);
            Assert.Equal(runId, Assert.Single(runs.Items).Id);
            ReconciliationExportResponse exported = (await Send(new ExportReconciliationRunQuery(runId))).Value;
            Assert.Contains(issueId.ToString("D"), Encoding.UTF8.GetString(exported.Content), StringComparison.Ordinal);
            Assert.True((await Send(new GetReconciliationRunQuery(Guid.NewGuid()))).IsFailure);
            Assert.True((await Send(new ExportReconciliationRunQuery(Guid.NewGuid()))).IsFailure);
            Assert.Equal("Local ACID", (await Send(new GetServiceCapabilitiesQuery())).Value.ConsistencyModel);
            await using var read = new SqlConnection(readOnly.ConnectionString);
            SqlException denied = await Assert.ThrowsAsync<SqlException>(() => read.ExecuteAsync(new CommandDefinition(
                "UPDATE finance.Wallets SET BalanceMinorUnits=0;", cancellationToken: token)));
            Assert.Equal(229, denied.Number);
            await using AsyncServiceScope rollback = provider.CreateAsyncScope();
            FinanceDbContext context = rollback.ServiceProvider.GetRequiredService<FinanceDbContext>();
            SqlException guarded = await Assert.ThrowsAsync<SqlException>(() => context.GetService<IMigrator>()
                .MigrateAsync("20261129053759_AddRetryAndDeadLetterFieldsToOutboxInbox", token));
            Assert.Equal(51306, guarded.Number);

            async Task<T> Send<T>(IRequest<T> request)
            {
                await using AsyncServiceScope scope = provider.CreateAsyncScope();
                return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request, token);
            }

            async Task UseHistoricalReceipt(string operation, string key, Guid resource, object payload)
            {
                string hash = Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(payload)));
                Assert.Equal(1, await sql.ExecuteAsync(new CommandDefinition("""
                    UPDATE finance.IdempotencyRecords SET Fingerprint=@hash
                    WHERE OperationName=@operation AND IdempotencyKey=@key AND ScopeKey=N'global'
                      AND ResourceId=@resource AND Fingerprint LIKE N'v2:%' AND CompletedAtUtc IS NOT NULL;
                    """, new { operation, key, resource, hash }, cancellationToken: token)));
            }
        }
        finally
        {
            using var poolKey = new SqlConnection(fixture.ConnectionString);
            SqlConnection.ClearPool(poolKey);
            await using var sql = new SqlConnection(admin.ConnectionString);
            await sql.ExecuteAsync(new CommandDefinition($"""
                IF DB_ID(N'{database}') IS NOT NULL
                BEGIN
                    ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                    DROP DATABASE [{database}];
                END;
                IF SUSER_ID(N'{readLogin}') IS NOT NULL DROP LOGIN [{readLogin}];
                """, cancellationToken: CancellationToken.None));
        }
    }

    private sealed class TestClock : IDateTimeProvider
    {
        public DateTime Now => UtcNow;
        public DateTime UtcNow => DateTime.UtcNow;
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1852", Justification = "DispatchProxy generates the derived type.")]
    internal class UnexpectedCustomerLookup : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => targetMethod?.Name switch
        {
            nameof(ICustomerStoreAccessApi.CanAccessFinancialScopeAsync) => Task.FromResult(!Equals(args?[0], DeniedActor)),
            nameof(ICustomerDirectoryApi.GetCustomerNamesAsync) => Task.FromResult<IReadOnlyDictionary<Guid, string>>(
                new Dictionary<Guid, string>()),
            _ => throw new InvalidOperationException($"Unexpected Customers call: {targetMethod?.Name}.")
        };
    }
}
