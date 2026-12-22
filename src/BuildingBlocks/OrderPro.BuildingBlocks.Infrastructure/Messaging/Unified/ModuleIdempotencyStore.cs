using Dapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using OrderPro.BuildingBlocks.Application.Idempotency;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

// Table identifiers come from the owning EF model and are quoted by the provider.
#pragma warning disable S2077
public sealed class ModuleIdempotencyStore<TDbContext>(TDbContext db) where TDbContext : DbContext
{
    public Task<IdempotencyRecord?> FindAsync(Guid id, string operationName, string scopeKey, CancellationToken ct) =>
        db.Set<IdempotencyRecord>().AsNoTracking().SingleOrDefaultAsync(row => row.Id == id
            && row.OperationName == operationName && row.ScopeKey == scopeKey, ct);

    public Task<IdempotencyRecord?> FindAsync(IdempotencyIdentity identity, CancellationToken ct) =>
        db.Set<IdempotencyRecord>().AsNoTracking().SingleOrDefaultAsync(row =>
            row.OperationName == identity.OperationName && row.ScopeKey == identity.ScopeKey
            && row.IdempotencyKey == identity.Key, ct);

    public async Task<Reservation> ReserveAsync(IdempotencyIdentity identity, string fingerprint, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ValidateFingerprint(fingerprint);
        ct.ThrowIfCancellationRequested();
        IDbContextTransaction transaction = db.Database.CurrentTransaction
            ?? throw new InvalidOperationException("Reserve the idempotency key in the owning business transaction.");
        string table = MessagingSql.Table<IdempotencyRecord>(db);
        var candidate = Guid.NewGuid();
        IdempotencyRecord persisted = await db.Database.GetDbConnection().QuerySingleAsync<IdempotencyRecord>(new CommandDefinition($"""
            DECLARE @existing uniqueidentifier;
            SELECT @existing=Id FROM {table} WITH (UPDLOCK,HOLDLOCK)
            WHERE OperationName=@OperationName AND ScopeKey=@ScopeKey AND IdempotencyKey=@Key;

            IF @existing IS NULL
            BEGIN
                INSERT INTO {table} (Id,OperationName,ScopeKey,IdempotencyKey,Fingerprint,ResultVersion)
                VALUES (@candidate,@OperationName,@ScopeKey,@Key,@fingerprint,1);
                SET @existing=@candidate;
            END;

            SELECT Id,OperationName,ScopeKey,IdempotencyKey,Fingerprint,ResourceId,Result,ResultVersion,
                CreatedAtUtc,CompletedAtUtc,ExpiresAtUtc FROM {table} WHERE Id=@existing;
            """, new { identity.OperationName, identity.ScopeKey, identity.Key, candidate, fingerprint },
            transaction.GetDbTransaction(), cancellationToken: ct));

        if (persisted.Id == candidate)
        {
            db.Set<IdempotencyRecord>().Attach(persisted);
            return new Reservation(persisted, ReservationState.New, transaction.TransactionId);
        }

        IdempotencyRecord record = db.Set<IdempotencyRecord>().Local.FirstOrDefault(row => row.Id == persisted.Id) ?? persisted;
        if (!string.Equals(record.Fingerprint, fingerprint, StringComparison.Ordinal))
        {
            UnifiedMessagingDiagnostics.IdempotencyConflicts.Add(1);
            return new Reservation(record, ReservationState.Conflict, transaction.TransactionId);
        }

        // A completion still tracked in this transaction is not a durable replay.
        if (persisted.CompletedAtUtc is null)
        {
            return new Reservation(record, ReservationState.Incomplete, transaction.TransactionId);
        }

        UnifiedMessagingDiagnostics.IdempotencyReplays.Add(1);
        return new Reservation(record, ReservationState.Completed, transaction.TransactionId);
    }

    public void Complete(Reservation reservation, Guid resourceId, DateTime completedUtc, DateTime? expiresUtc = null)
    {
        ArgumentNullException.ThrowIfNull(reservation);
        if (reservation.State != ReservationState.New || reservation.Record.CompletedAtUtc is not null
            || db.Database.CurrentTransaction?.TransactionId != reservation.TransactionId
            || db.Entry(reservation.Record).State is not (EntityState.Unchanged or EntityState.Modified))
        {
            throw new InvalidOperationException("Only a new reservation may be completed in its owning transaction.");
        }

        CompleteRecord(reservation.Record, resourceId, completedUtc, expiresUtc);
    }

    public void StageCompleted(Guid id, IdempotencyIdentity identity, string fingerprint, Guid resourceId, DateTime timestamp)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ValidateFingerprint(fingerprint);
        var completed = new IdempotencyRecord
        {
            Id = id, OperationName = identity.OperationName, ScopeKey = identity.ScopeKey,
            IdempotencyKey = identity.Key, Fingerprint = fingerprint, CreatedAtUtc = timestamp
        };
        CompleteRecord(completed, resourceId, timestamp, null);
        db.Set<IdempotencyRecord>().Add(completed);
    }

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

    public enum ReservationState { New, Completed, Conflict, Incomplete }

    public sealed class Reservation
    {
        internal Reservation(IdempotencyRecord record, ReservationState state, Guid transactionId)
        {
            Record = record;
            State = state;
            TransactionId = transactionId;
        }

        public IdempotencyRecord Record { get; }
        public ReservationState State { get; }
        public bool IsNew => State == ReservationState.New;
        public bool Conflict => State == ReservationState.Conflict;
        internal Guid TransactionId { get; }
    }
}
#pragma warning restore S2077
