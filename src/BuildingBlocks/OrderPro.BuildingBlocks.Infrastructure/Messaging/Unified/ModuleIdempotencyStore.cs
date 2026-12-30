using Dapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using OrderPro.BuildingBlocks.Application.Idempotency;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

// Table identifiers come from the owning EF model and are quoted by the provider.
#pragma warning disable S2077
public sealed class ModuleIdempotencyStore<TDbContext>(TDbContext db) where TDbContext : DbContext
{
    public async Task<BusinessIdempotencyResult> InspectAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken)
    {
        BusinessIdempotencyResult? historical = await InspectHistoricalAsync(request, cancellationToken);
        if (historical is not null)
        {
            return historical;
        }

        IdempotencyRecord? record = await FindAsync(request.Identity, cancellationToken);
        return record is null
            ? new(BusinessIdempotencyStatus.Available)
            : Inspect(record, BusinessIdempotencyFingerprint.MatchesApproved(record.Fingerprint, request.Fingerprint, request.CompatibleFingerprints), request.RecordId,
                legacyReplay: !BusinessIdempotencyFingerprint.MatchesExact(record.Fingerprint, request.Fingerprint));
    }

    public async Task<BusinessIdempotencyResult> ReserveAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken)
    {
        RequireTransaction();
        BusinessIdempotencyResult? historical = await InspectHistoricalAsync(request, cancellationToken);
        if (historical is not null)
        {
            return historical;
        }

        Reservation reservation = await ReserveCoreAsync(request.Identity, request.Fingerprint, request.RecordId, cancellationToken, request.CompatibleFingerprints);
        if (reservation.IsNew)
        {
            return new OwnedBusinessReservation(reservation);
        }
        BusinessIdempotencyResult result = Inspect(reservation.Record, !reservation.Conflict, request.RecordId,
            incomplete: reservation.State == ReservationState.Incomplete,
            legacyReplay: !BusinessIdempotencyFingerprint.MatchesExact(reservation.Record.Fingerprint, request.Fingerprint));
        // SQL collation (not a CLR approximation) identifies aliases of an owned staged key.
        // This is still Incomplete outside the batch that owns the matching completion.
        return result.Status == BusinessIdempotencyStatus.Incomplete && reservation.Record.CompletedAtUtc.HasValue
            ? result with { StagedIdentity = new IdempotencyIdentity(reservation.Record.OperationName, reservation.Record.ScopeKey, reservation.Record.IdempotencyKey) }
            : result;
    }

    public void Complete(BusinessIdempotencyResult reservation, Guid resourceId, DateTime completedUtc, string? payload = null)
    {
        if (reservation is not OwnedBusinessReservation owned)
        {
            throw new InvalidOperationException("Only a new reservation may be completed.");
        }

        Complete(owned.Reservation, resourceId, completedUtc);
        owned.Reservation.Record.Result = payload;
    }

    public void CompleteVersioned(BusinessIdempotencyResult reservation, IdempotencyCompletion completion)
    {
        ArgumentNullException.ThrowIfNull(completion);
        if (reservation is not OwnedBusinessReservation owned)
        {
            throw new InvalidOperationException("Only a new reservation may be completed.");
        }
        RequireNewReservation(owned.Reservation);
        IdempotencyRecord record = owned.Reservation.Record;
        record.ResourceId = completion.ResourceId;
        record.Result = completion.Payload;
        record.ResultVersion = completion.ResultVersion;
        record.CompletedAtUtc = completion.CompletedUtc;
        record.ExpiresAtUtc = null;
    }

    private async Task<BusinessIdempotencyResult?> InspectHistoricalAsync(BusinessIdempotencyRequest request, CancellationToken ct)
    {
        if (request.HistoricalIdentity is not { } identity)
        {
            return null;
        }

        IdempotencyRecord? record = request.RecordId is Guid id
            ? await FindAsync(id, identity.OperationName, identity.ScopeKey, ct)
            : null;
        record ??= await FindAsync(identity, ct);
        if (record is null)
        {
            return null;
        }

        if (!BusinessIdempotencyFingerprint.MatchesAny(record.Fingerprint, request.HistoricalFingerprints)
            || (request.RecordId.HasValue && !string.Equals(identity.Key, record.IdempotencyKey, StringComparison.Ordinal)))
        {
            return new(BusinessIdempotencyStatus.Conflict);
        }

        return Inspect(record, fingerprintMatches: true, request.RecordId, legacyReplay: true);
    }

    private static BusinessIdempotencyResult Inspect(IdempotencyRecord record, bool fingerprintMatches, Guid? expectedId,
        bool incomplete = false, bool legacyReplay = false)
    {
        if (!fingerprintMatches || (expectedId is Guid id && id != record.Id))
        {
            return new(BusinessIdempotencyStatus.Conflict);
        }

        return incomplete || record.CompletedAtUtc is null || !IdempotencyCompletion.HasEvidence(record.ResourceId, record.Result, record.ResultVersion)
            ? new(BusinessIdempotencyStatus.Incomplete) { InvalidEvidence = record.CompletedAtUtc.HasValue && !IdempotencyCompletion.HasEvidence(record.ResourceId, record.Result, record.ResultVersion) }
            : new(BusinessIdempotencyStatus.Replay, record.ResourceId, record.Result)
            { ResultVersion = record.ResultVersion, IsLegacyReplay = legacyReplay };
    }

    public Task<IdempotencyRecord?> FindAsync(Guid id, string operationName, string scopeKey, CancellationToken ct) =>
        db.Set<IdempotencyRecord>().AsNoTracking().SingleOrDefaultAsync(row => row.Id == id
            && row.OperationName == operationName && row.ScopeKey == scopeKey, ct);

    public Task<IdempotencyRecord?> FindAsync(IdempotencyIdentity identity, CancellationToken ct) =>
        db.Set<IdempotencyRecord>().AsNoTracking().SingleOrDefaultAsync(row =>
            row.OperationName == identity.OperationName && row.ScopeKey == identity.ScopeKey
            && row.IdempotencyKey == identity.Key, ct);

    public Task<Reservation> ReserveAsync(IdempotencyIdentity identity, string fingerprint, CancellationToken ct) =>
        ReserveCoreAsync(identity, fingerprint, null, ct);

    private async Task<Reservation> ReserveCoreAsync(IdempotencyIdentity identity, string fingerprint, Guid? recordId, CancellationToken ct, IReadOnlyList<string>? compatibleFingerprints = null)
    {
        ArgumentNullException.ThrowIfNull(identity);
        IdempotencyFingerprintCapacity.Validate(fingerprint);
        ct.ThrowIfCancellationRequested();
        IDbContextTransaction transaction = RequireTransaction();
        string table = MessagingSql.Table<IdempotencyRecord>(db);
        Guid candidate = recordId ?? Guid.NewGuid();
        await using SqlMapper.GridReader reader = await db.Database.GetDbConnection().QueryMultipleAsync(new CommandDefinition($"""
            DECLARE @existing uniqueidentifier, @added bit=0, @identityConflict bit=0;
            SELECT @existing=Id FROM {table} WITH (UPDLOCK,HOLDLOCK)
            WHERE OperationName=@OperationName AND ScopeKey=@ScopeKey AND IdempotencyKey=@Key;

            IF @existing IS NULL AND @preserveId=1
            BEGIN
                SELECT @existing=Id FROM {table} WITH (UPDLOCK,HOLDLOCK) WHERE Id=@candidate;
                IF @existing IS NOT NULL SET @identityConflict=1;
            END;

            IF @existing IS NULL
            BEGIN
                INSERT INTO {table} (Id,OperationName,ScopeKey,IdempotencyKey,Fingerprint,ResultVersion)
                VALUES (@candidate,@OperationName,@ScopeKey,@Key,@fingerprint,{IdempotencyCompletion.LegacyResourceVersion});
                SET @existing=@candidate;
                SET @added=1;
            END;

            SELECT CONVERT(int, CASE WHEN @added=1 THEN 1 WHEN @identityConflict=1 THEN -1 ELSE 0 END);
            SELECT Id,OperationName,ScopeKey,IdempotencyKey,Fingerprint,ResourceId,Result,ResultVersion,
                CreatedAtUtc,CompletedAtUtc,ExpiresAtUtc FROM {table} WHERE Id=@existing;
            """, new { identity.OperationName, identity.ScopeKey, identity.Key, candidate, fingerprint, preserveId = recordId.HasValue },
            transaction.GetDbTransaction(), cancellationToken: ct));
        int outcome = await reader.ReadSingleAsync<int>();
        IdempotencyRecord persisted = await reader.ReadSingleAsync<IdempotencyRecord>();

        if (outcome == 1)
        {
            db.Set<IdempotencyRecord>().Attach(persisted);
            return new Reservation(persisted, ReservationState.New, transaction.TransactionId);
        }

        IdempotencyRecord record = db.Set<IdempotencyRecord>().Local.FirstOrDefault(row => row.Id == persisted.Id) ?? persisted;
        if (outcome < 0 || !BusinessIdempotencyFingerprint.MatchesApproved(record.Fingerprint, fingerprint, compatibleFingerprints))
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

    public Guid GetOwningTransactionId() => RequireTransaction().TransactionId;

    public async Task ReleaseFailedBatchItemAsync(BusinessIdempotencyResult reservation, CancellationToken ct)
    {
        if (reservation is not OwnedBusinessReservation owned)
        {
            throw new InvalidOperationException("Only an owned new reservation may be released.");
        }
        RequireNewReservation(owned.Reservation);
        string table = MessagingSql.Table<IdempotencyRecord>(db);
        int deleted = await db.Database.GetDbConnection().ExecuteAsync(new CommandDefinition(
            $"DELETE FROM {table} WHERE Id=@id AND CompletedAtUtc IS NULL",
            new { id = owned.Reservation.Record.Id }, RequireTransaction().GetDbTransaction(), cancellationToken: ct));
        if (deleted != 1)
        {
            throw new InvalidOperationException("Failed batch item reservation could not be released.");
        }
        db.Entry(owned.Reservation.Record).State = EntityState.Detached;
    }

    private IDbContextTransaction RequireTransaction() => db.Database.CurrentTransaction
        ?? throw new InvalidOperationException("Reserve the idempotency key in the owning business transaction.");

    private sealed record OwnedBusinessReservation(Reservation Reservation) : BusinessIdempotencyResult(BusinessIdempotencyStatus.Reserved);

    public void Complete(Reservation reservation, Guid resourceId, DateTime completedUtc, DateTime? expiresUtc = null)
    {
        RequireNewReservation(reservation);
        CompleteRecord(reservation.Record, resourceId, completedUtc, expiresUtc);
    }

    private void RequireNewReservation(Reservation reservation)
    {
        ArgumentNullException.ThrowIfNull(reservation);
        if (reservation.State != ReservationState.New || reservation.Record.CompletedAtUtc is not null
            || db.Database.CurrentTransaction?.TransactionId != reservation.TransactionId
            || db.Entry(reservation.Record).State is not (EntityState.Unchanged or EntityState.Modified))
        {
            throw new InvalidOperationException("Only a new reservation may be completed in its owning transaction.");
        }
    }

    public void StageCompleted(Guid id, IdempotencyIdentity identity, string fingerprint, Guid resourceId, DateTime timestamp)
    {
        ArgumentNullException.ThrowIfNull(identity);
        IdempotencyFingerprintCapacity.Validate(fingerprint);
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
        record.ResultVersion = IdempotencyCompletion.LegacyResourceVersion;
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
