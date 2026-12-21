using System.Data.Common;
using Dapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using OrderPro.BuildingBlocks.Application.Idempotency;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

// Table identifiers come from the owning EF model and are quoted by the provider.
#pragma warning disable S2077
public sealed class ModuleIdempotencyStore<TDbContext>(TDbContext db) where TDbContext : DbContext
{
    public Task<IdempotencyRecord?> FindAsync(Guid id, CancellationToken ct) =>
        db.Set<IdempotencyRecord>().AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, ct);

    public Task<IdempotencyRecord?> FindAsync(IdempotencyIdentity identity, CancellationToken ct) =>
        db.Set<IdempotencyRecord>().AsNoTracking().SingleOrDefaultAsync(row =>
            row.OperationName == identity.OperationName && row.ScopeKey == identity.ScopeKey
            && row.IdempotencyKey == identity.Key, ct);

    public async Task<Reservation> ReserveAsync(IdempotencyIdentity identity, string fingerprint, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ValidateFingerprint(fingerprint);
        IDbContextTransaction transaction = db.Database.CurrentTransaction
            ?? throw new InvalidOperationException("Reserve the idempotency key in the owning business transaction.");
        string table = MessagingSql.Table<IdempotencyRecord>(db);
        DbConnection connection = db.Database.GetDbConnection();
        IdempotencyRecord? existing = await connection.QuerySingleOrDefaultAsync<IdempotencyRecord>(new CommandDefinition($"""
            SELECT * FROM {table} WITH (UPDLOCK,HOLDLOCK)
            WHERE OperationName=@OperationName AND ScopeKey=@ScopeKey AND IdempotencyKey=@Key;
            """, identity, transaction.GetDbTransaction(), cancellationToken: ct));

        if (existing is not null)
        {
            bool conflict = !string.Equals(existing.Fingerprint, fingerprint, StringComparison.Ordinal);
            if (conflict)
            {
                UnifiedMessagingDiagnostics.IdempotencyConflicts.Add(1);
            }
            else
            {
                UnifiedMessagingDiagnostics.IdempotencyReplays.Add(1);
            }

            return new Reservation(existing, IsNew: false, conflict);
        }

        IdempotencyRecord pending = Create(Guid.NewGuid(), identity, fingerprint, default);
        db.Set<IdempotencyRecord>().Add(pending);
        return new Reservation(pending, IsNew: true, Conflict: false);
    }

    public void Complete(Reservation reservation, Guid resourceId, DateTime completedUtc, DateTime? expiresUtc = null)
    {
        if (!reservation.IsNew || reservation.Conflict || db.Entry(reservation.Record).State != EntityState.Added
            || db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Only a new reservation may be completed in its owning transaction.");
        }

        CompleteRecord(reservation.Record, resourceId, completedUtc, expiresUtc);
    }

    public void StageCompleted(Guid id, IdempotencyIdentity identity, string fingerprint, Guid resourceId, DateTime timestamp)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ValidateFingerprint(fingerprint);
        IdempotencyRecord completed = Create(id, identity, fingerprint, timestamp);
        CompleteRecord(completed, resourceId, timestamp, null);
        db.Set<IdempotencyRecord>().Add(completed);
    }

    private static IdempotencyRecord Create(Guid id, IdempotencyIdentity identity, string fingerprint, DateTime timestamp) =>
        new()
        {
            Id = id,
            OperationName = identity.OperationName,
            ScopeKey = identity.ScopeKey,
            IdempotencyKey = identity.Key,
            Fingerprint = fingerprint,
            CreatedAtUtc = timestamp
        };

    private static void CompleteRecord(IdempotencyRecord record, Guid resourceId, DateTime completedUtc, DateTime? expiresUtc)
    {
        record.ResourceId = resourceId;
        record.CompletedAtUtc = completedUtc;
        record.ExpiresAtUtc = expiresUtc;
        record.ResultVersion = 1;
    }

    private static void ValidateFingerprint(string fingerprint)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fingerprint);
        if (fingerprint.Length > 64)
        {
            throw new ArgumentOutOfRangeException(nameof(fingerprint));
        }
    }

    public sealed record Reservation(IdempotencyRecord Record, bool IsNew, bool Conflict);
}
#pragma warning restore S2077
