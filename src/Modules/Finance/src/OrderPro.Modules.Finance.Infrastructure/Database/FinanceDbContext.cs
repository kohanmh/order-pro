using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.Modules.Finance.Domain.CreditNotes;
using OrderPro.Modules.Finance.Domain.Credits;
using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.Modules.Finance.Domain.Mutations;
using OrderPro.Modules.Finance.Domain.Wallets;

namespace OrderPro.Modules.Finance.Infrastructure.Database;

public sealed class FinanceDbContext(DbContextOptions<FinanceDbContext> options) : DbContext(options), IUnitOfWork
{
    internal DbSet<CreditAccount> CreditAccounts { get; set; }
    internal DbSet<CreditReservation> CreditReservations { get; set; }
    internal DbSet<CreditLedger> CreditLedgers { get; set; }
    internal DbSet<Wallet> Wallets { get; set; }
    internal DbSet<WalletLedger> WalletLedgers { get; set; }
    internal DbSet<WalletTopUpRequest> WalletTopUpRequests { get; set; }
    internal DbSet<WalletTransaction> WalletTransactions { get; set; }
    internal DbSet<Invoice> Invoices { get; set; }
    internal DbSet<InvoiceLine> InvoiceLines { get; set; }
    internal DbSet<PaymentEntry> PaymentEntries { get; set; }
    internal DbSet<CreditNote> CreditNotes { get; set; }
    internal DbSet<CreditNoteLine> CreditNoteLines { get; set; }
    internal DbSet<FinanceMutationReceipt> FinanceMutationReceipts { get; set; }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        EnsureLedgerIsAppendOnly();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        EnsureLedgerIsAppendOnly();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.Finance);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FinanceDbContext).Assembly);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(OutboxMessageConfiguration).Assembly);
    }

    private void EnsureLedgerIsAppendOnly()
    {
        if (ChangeTracker.Entries<CreditLedger>().Any(x => x.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<WalletLedger>().Any(x => x.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<WalletTransaction>().Any(x => x.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<PaymentEntry>().Any(x => x.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<CreditNoteLine>().Any(x => x.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<FinanceMutationReceipt>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
        {
            throw new InvalidOperationException("Finance ledger, payment and mutation records are append-only.");
        }
    }
}
