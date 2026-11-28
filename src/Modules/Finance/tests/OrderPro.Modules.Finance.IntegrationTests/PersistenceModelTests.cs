using OrderPro.Modules.Finance.Domain.CreditAccounts;
using OrderPro.Modules.Finance.Domain.CreditLedgers;
using OrderPro.Modules.Finance.Domain.CreditNotes;
using OrderPro.Modules.Finance.Domain.CreditNotes.CreditNoteLines;
using OrderPro.Modules.Finance.Domain.CreditReservations;
using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.Modules.Finance.Domain.Invoices.PaymentEntries;
using OrderPro.Modules.Finance.Domain.WalletLedgers;
using OrderPro.Modules.Finance.Domain.Wallets;
using OrderPro.Modules.Finance.Domain.WalletTopUpRequests;
using OrderPro.Modules.Finance.Domain.WalletTransactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using OrderPro.Modules.Finance.Infrastructure.Database;

namespace OrderPro.Modules.Finance.IntegrationTests;

public sealed class PersistenceModelTests
{
    [Fact]
    public void ModelContainsOwnedSchemaWithoutInboxOutbox()
    {
        using FinanceDbContext context = CreateContext();

        Assert.Equal("finance", context.Model.GetDefaultSchema());
        Assert.Null(context.Model.FindEntityType("OrderPro.Modules.Finance.Domain.OutboxRecord"));
        Assert.Null(context.Model.FindEntityType("OrderPro.Modules.Finance.Domain.InboxRecord"));

        IEntityType account = context.Model.FindEntityType(typeof(CreditAccount))!;
        IEntityType reservation = context.Model.FindEntityType(typeof(CreditReservation))!;
        IEntityType ledger = context.Model.FindEntityType(typeof(CreditLedger))!;
        Assert.NotNull(account);
        Assert.NotNull(reservation);
        Assert.NotNull(ledger);
        Assert.True(account.FindProperty(nameof(CreditAccount.RowVersion))!.IsConcurrencyToken);
        Assert.DoesNotContain(account.GetIndexes(), index => index.IsUnique);
        Assert.DoesNotContain(ledger.GetIndexes(), index => index.IsUnique);
        Assert.Null(account.FindProperty("TenantId"));

        IEntityType wallet = context.Model.FindEntityType(typeof(Wallet))!;
        IEntityType walletLedger = context.Model.FindEntityType(typeof(WalletLedger))!;
        Assert.True(wallet.FindProperty(nameof(Wallet.RowVersion))!.IsConcurrencyToken);
        Assert.DoesNotContain(walletLedger.GetIndexes(), index => index.IsUnique);

        IEntityType invoice = context.Model.FindEntityType(typeof(Invoice))!;
        IEntityType payment = context.Model.FindEntityType(typeof(PaymentEntry))!;
        Assert.True(invoice.FindProperty(nameof(Invoice.RowVersion))!.IsConcurrencyToken);
        Assert.Equal(64, payment.FindProperty(nameof(PaymentEntry.RequestFingerprint))!.GetMaxLength());
        Assert.DoesNotContain(payment.GetIndexes(), x => x.IsUnique);

        IEntityType topUp = context.Model.FindEntityType(typeof(WalletTopUpRequest))!;
        Assert.True(topUp.FindProperty(nameof(WalletTopUpRequest.RowVersion))!.IsConcurrencyToken);
        Assert.DoesNotContain(topUp.GetIndexes(), x => x.IsUnique);
        Assert.NotNull(context.Model.FindEntityType(typeof(WalletTransaction)));

        IEntityType creditNote = context.Model.FindEntityType(typeof(CreditNote))!;
        Assert.True(creditNote.FindProperty(nameof(CreditNote.RowVersion))!.IsConcurrencyToken);
        Assert.NotNull(creditNote.FindProperty(nameof(CreditNote.IssuedAtUtc)));
        Assert.DoesNotContain(creditNote.GetIndexes(), x => x.IsUnique);
        Assert.NotNull(context.Model.FindEntityType(typeof(CreditNoteLine)));
        Assert.All(
            new[] { typeof(CreditAccount), typeof(Wallet), typeof(Invoice), typeof(CreditNote) },
            type => Assert.Null(context.Model.FindEntityType(type)!.FindProperty("TenantId")));
    }

    [Fact]
    public void LedgerRejectsModificationBeforeDatabaseWrite()
    {
        using FinanceDbContext context = CreateContext();
        CreditLedger entry = CreditLedger.Record(
            Guid.NewGuid(),
            null,
            null,
            CreditOperationType.Reserved,
            1,
            "immutable",
            DateTime.UtcNow,
            null).Value;
        context.Attach(entry);
        context.Entry(entry).State = EntityState.Deleted;

        Assert.Throws<InvalidOperationException>(() => context.SaveChanges());
    }

    [Fact]
    public void CreditNoteIssueDateOrderingTranslatesToSql()
    {
        using FinanceDbContext context = CreateContext();
        string sql = context.Set<CreditNote>().AsNoTracking()
            .OrderByDescending(x => x.IssuedAtUtc)
            .Take(500)
            .ToQueryString();

        Assert.Contains("ORDER BY", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("IssuedAtUtc", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void PaymentLedgerRejectsDeletion()
    {
        using FinanceDbContext context = CreateContext();
        PaymentEntry row = PaymentEntry.Record(
            Guid.NewGuid(),
            null,
            PaymentEntryType.Payment,
            1,
            "bank",
            string.Empty,
            "immutable",
            DateTime.UtcNow,
            string.Empty).Value;
        context.Attach(row);
        context.Entry(row).State = EntityState.Deleted;
        Assert.Throws<InvalidOperationException>(() => context.SaveChanges());
    }

    [Fact]
    public void CreditNoteLinesRejectDeletion()
    {
        using FinanceDbContext context = CreateContext();
        CreditNoteLine row = CreditNoteLine.Create(Guid.NewGuid(), Guid.NewGuid(), 1, 1, 0, 0, 0).Value;
        context.Attach(row);
        context.Entry(row).State = EntityState.Deleted;
        Assert.Throws<InvalidOperationException>(() => context.SaveChanges());
    }

    internal static FinanceDbContext CreateContext()
    {
        DbContextOptions<FinanceDbContext> options = new DbContextOptionsBuilder<FinanceDbContext>()
            .UseSqlServer("Server=localhost;Database=ModelOnly;User Id=sa;Password=NotUsed_123!;TrustServerCertificate=True")
            .Options;
        return new FinanceDbContext(options);
    }
}
