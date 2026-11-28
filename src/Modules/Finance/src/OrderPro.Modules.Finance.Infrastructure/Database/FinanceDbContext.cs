using OrderPro.Modules.Finance.Domain.CreditAccounts;
using OrderPro.Modules.Finance.Domain.CreditLedgers;
using OrderPro.Modules.Finance.Domain.CreditNotes;
using OrderPro.Modules.Finance.Domain.CreditNotes.CreditNoteLines;
using OrderPro.Modules.Finance.Domain.CreditReservations;
using OrderPro.Modules.Finance.Domain.FinanceMutationReceipts;
using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.Modules.Finance.Domain.Invoices.InvoiceLines;
using OrderPro.Modules.Finance.Domain.Invoices.PaymentEntries;
using OrderPro.Modules.Finance.Domain.ReconciliationRuns;
using OrderPro.Modules.Finance.Domain.ReconciliationRuns.ReconciliationIssues;
using OrderPro.Modules.Finance.Domain.WalletLedgers;
using OrderPro.Modules.Finance.Domain.Wallets;
using OrderPro.Modules.Finance.Domain.WalletTopUpRequests;
using OrderPro.Modules.Finance.Domain.WalletTransactions;
using System.Data;
using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Inbox;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.Finance.Application.Abstractions.Data;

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
    internal DbSet<ReconciliationRun> ReconciliationRuns { get; set; }
    internal DbSet<ReconciliationIssue> ReconciliationIssues { get; set; }

    public async Task<Result> SaveAsync(
        Error concurrencyError,
        Error conflictError,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure(concurrencyError);
        }
        catch (DbUpdateException)
        {
            return Result.Failure(conflictError);
        }
    }

    public Task<Result<T>> ExecuteSerializableAsync<T>(
        Func<CancellationToken, Task<Result<T>>> action,
        Error concurrencyError,
        Error conflictError,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(action, concurrencyError, conflictError, cancellationToken);

    public async Task<Result> ExecuteSerializableAsync(
        Func<CancellationToken, Task<Result>> action,
        Error concurrencyError,
        Error conflictError,
        CancellationToken cancellationToken = default)
    {
        Result<bool> result = await ExecuteAsync(
            async ct =>
            {
                Result inner = await action(ct);
                return inner.IsFailure ? Result.Failure<bool>(inner.Error) : Result.Success(true);
            },
            concurrencyError,
            conflictError,
            cancellationToken);

        return result.IsFailure ? Result.Failure(result.Error) : Result.Success();
    }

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
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(OutboxMessageConsumerConfiguration).Assembly);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(InboxMessageConfiguration).Assembly);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(InboxMessageConsumerConfiguration).Assembly);
    }

    private async Task<Result<T>> ExecuteAsync<T>(
        Func<CancellationToken, Task<Result<T>>> action,
        Error concurrencyError,
        Error conflictError,
        CancellationToken cancellationToken)
    {
        await using Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction =
            await Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

        try
        {
            Result<T> result = await action(cancellationToken);
            if (result.IsFailure)
            {
                return result;
            }

            await SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure<T>(concurrencyError);
        }
        catch (DbUpdateException)
        {
            return Result.Failure<T>(conflictError);
        }
    }

    private void EnsureLedgerIsAppendOnly()
    {
        if (ChangeTracker.Entries<CreditLedger>().Any(x => x.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<WalletLedger>().Any(x => x.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<WalletTransaction>().Any(x => x.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<PaymentEntry>().Any(x => x.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<CreditNoteLine>().Any(x => x.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<FinanceMutationReceipt>().Any(x => x.State is EntityState.Modified or EntityState.Deleted)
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
