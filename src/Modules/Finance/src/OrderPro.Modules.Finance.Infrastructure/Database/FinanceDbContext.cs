using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Finance.Domain.CreditLedgers;
using OrderPro.Modules.Finance.Domain.CreditNotes.CreditNoteLines;
using OrderPro.Modules.Finance.Domain.Invoices.PaymentEntries;
using OrderPro.Modules.Finance.Domain.ReconciliationRuns;
using OrderPro.Modules.Finance.Domain.ReconciliationRuns.ReconciliationIssues;
using OrderPro.Modules.Finance.Domain.WalletLedgers;
using OrderPro.Modules.Finance.Domain.WalletTransactions;
using Microsoft.EntityFrameworkCore;

namespace OrderPro.Modules.Finance.Infrastructure.Database;

public sealed class FinanceDbContext : ModuleDbContext
{
    public FinanceDbContext(DbContextOptions<FinanceDbContext> options) : base(options)
    {
        SavingChanges += (_, _) => EnsureLedgerIsAppendOnly();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.Finance);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FinanceDbContext).Assembly);

        modelBuilder.ConfigureModuleMessaging(Schemas.Finance, useCoveringInboxClaimIndex: true);
    }

    private void EnsureLedgerIsAppendOnly()
    {
        if (ChangeTracker.Entries<CreditLedger>().Any(x => x.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<WalletLedger>().Any(x => x.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<WalletTransaction>().Any(x => x.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<PaymentEntry>().Any(x => x.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<CreditNoteLine>().Any(x => x.State is EntityState.Modified or EntityState.Deleted)
            || IdempotencyHistoryIntegrity.HasDestructiveChanges(this)
            || ChangeTracker.Entries<ReconciliationRun>().Any(x => x.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<ReconciliationIssue>().Any(x => x.State is EntityState.Deleted))
        {
            throw new InvalidOperationException("Finance ledger, payment and mutation records are append-only.");
        }

        foreach (Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<ReconciliationIssue> entry in
                 ChangeTracker.Entries<ReconciliationIssue>().Where(x => x.State == EntityState.Modified))
        {
            if (entry.Property(x => x.Scope).IsModified
                || entry.Property(x => x.ResourceId).IsModified
                || entry.Property(x => x.CachedMinorUnits).IsModified
                || entry.Property(x => x.LedgerMinorUnits).IsModified
                || entry.Property(x => x.DifferenceMinorUnits).IsModified
                || entry.Property(x => x.RunId).IsModified)
            {
                throw new InvalidOperationException("Reconciliation issue snapshot fields are immutable.");
            }
        }
    }
}
