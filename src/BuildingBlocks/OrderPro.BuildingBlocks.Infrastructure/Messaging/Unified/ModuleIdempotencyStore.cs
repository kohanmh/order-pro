using System.Text.Json;
using Dapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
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
        return InspectCurrent(request, record);
    }

    private static BusinessIdempotencyResult InspectCurrent(BusinessIdempotencyRequest request, IdempotencyRecord? record) =>
        record is null
            ? new(BusinessIdempotencyStatus.Available)
            : Inspect(record, BusinessIdempotencyFingerprint.MatchesApproved(record.Fingerprint, request.Fingerprint, request.CompatibleFingerprints), request.RecordId,
                legacyReplay: !BusinessIdempotencyFingerprint.MatchesExact(record.Fingerprint, request.Fingerprint));

    public async Task<IReadOnlyList<BusinessIdempotencyResult>> InspectBatchAsync(
        IReadOnlyList<BusinessIdempotencyRequest> requests, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(requests);
        cancellationToken.ThrowIfCancellationRequested();
        if (requests.Count == 0)
        {
            return [];
        }
        if (requests.Count > IdempotencyInspectionBatch.MaxSize ||
            requests.Any(request => request.HistoricalIdentity is not null || request.RecordId is not null))
        {
            throw new ArgumentException("Only bounded batches of simple receipt identities are supported.", nameof(requests));
        }

        string table = MessagingSql.Table<IdempotencyRecord>(db);
        // Only identity fields cross the persistence boundary. SQL, not CLR comparison, resolves
        // duplicates and collation-equivalent keys; the ordinal preserves every input occurrence.
        string json = JsonSerializer.Serialize(requests.Select((request, ordinal) => new
        {
            ordinal, request.Identity.OperationName, request.Identity.ScopeKey, request.Identity.Key
        }));
        var command = new CommandDefinition($"""
            SELECT input.Ordinal, receipt.Id, receipt.OperationName, receipt.ScopeKey, receipt.IdempotencyKey,
                receipt.Fingerprint, receipt.ResourceId, receipt.Result, receipt.ResultVersion,
                receipt.CreatedAtUtc, receipt.CompletedAtUtc, receipt.ExpiresAtUtc
            FROM OPENJSON(@json) WITH (
                Ordinal int '$.ordinal',
                OperationName nvarchar({IdempotencyIdentity.MaxOperationLength}) '$.OperationName',
                ScopeKey nvarchar({IdempotencyIdentity.MaxScopeLength}) '$.ScopeKey',
                IdempotencyKey nvarchar({IdempotencyIdentity.MaxKeyLength}) '$.Key'
            ) input
            JOIN {table} receipt ON receipt.OperationName = input.OperationName
                AND receipt.ScopeKey = input.ScopeKey AND receipt.IdempotencyKey = input.IdempotencyKey;
            """, new { json }, db.Database.CurrentTransaction?.GetDbTransaction(),
            commandTimeout: db.Database.GetCommandTimeout(), cancellationToken: cancellationToken);
        IEnumerable<(int Ordinal, IdempotencyRecord Record)> matches =
            await db.Database.GetDbConnection().QueryAsync<int, IdempotencyRecord, (int, IdempotencyRecord)>(
                command, (ordinal, record) => (ordinal, record), splitOn: "Id");
        var results = new BusinessIdempotencyResult[requests.Count];
        foreach ((int Ordinal, IdempotencyRecord Record) match in matches)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if ((uint)match.Ordinal >= (uint)results.Length || results[match.Ordinal] is not null)
            {
                throw new InvalidOperationException("Inspection batch returned invalid ordinal correlation.");
            }
            results[match.Ordinal] = InspectCurrent(requests[match.Ordinal], match.Record);
        }
        for (int index = 0; index < results.Length; index++)
        {
            results[index] ??= InspectCurrent(requests[index], null);
        }
        return results;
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

    public async Task<IReadOnlyList<BusinessIdempotencyResult?>> ReserveBatchAsync(
        IReadOnlyList<BusinessIdempotencyRequest> requests, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(requests);
        cancellationToken.ThrowIfCancellationRequested();
        IDbContextTransaction transaction = RequireTransaction();
        if (requests.Count == 0)
        {
            return [];
        }
        if (requests.Count > IdempotencyInspectionBatch.MaxSize ||
            requests.Any(request => request.HistoricalIdentity is not null || request.RecordId is not null))
        {
            throw new ArgumentException("Only bounded batches of simple receipt identities are supported.", nameof(requests));
        }

        foreach (BusinessIdempotencyRequest request in requests)
        {
            IdempotencyFingerprintCapacity.Validate(request.Fingerprint);
        }

        string table = MessagingSql.Table<IdempotencyRecord>(db);
        string json = JsonSerializer.Serialize(requests.Select((request, ordinal) => new
        {
            ordinal, id = Guid.NewGuid(), request.Identity.OperationName, request.Identity.ScopeKey,
            request.Identity.Key, request.Fingerprint
        }));

        // Inherit the actual receipt column collations before grouping. Leave later aliases to
        // the scalar path after the earlier item's completion or release is known.
        var command = new CommandDefinition($"""
            -- Business idempotency batch reservation
            SET NOCOUNT ON;
            SELECT TOP (0) CONVERT(int, NULL) AS Ordinal, Id, OperationName, ScopeKey, IdempotencyKey, Fingerprint
            INTO #IdempotencyCandidates FROM {table};
            INSERT INTO #IdempotencyCandidates (Ordinal, Id, OperationName, ScopeKey, IdempotencyKey, Fingerprint)
            SELECT Ordinal, Id, OperationName, ScopeKey, IdempotencyKey, Fingerprint
            FROM OPENJSON(@json) WITH (
                Ordinal int '$.ordinal', Id uniqueidentifier '$.id',
                OperationName nvarchar({IdempotencyIdentity.MaxOperationLength}) '$.OperationName',
                ScopeKey nvarchar({IdempotencyIdentity.MaxScopeLength}) '$.ScopeKey',
                IdempotencyKey nvarchar({IdempotencyIdentity.MaxKeyLength}) '$.Key',
                Fingerprint varchar({IdempotencyFingerprintCapacity.MaxLength}) '$.Fingerprint'
            );

            WITH Ranked AS (
                SELECT *, ROW_NUMBER() OVER (
                    PARTITION BY OperationName, ScopeKey, IdempotencyKey ORDER BY Ordinal) AS Occurrence
                FROM #IdempotencyCandidates
            )
            SELECT candidate.Ordinal, candidate.Id, candidate.OperationName, candidate.ScopeKey,
                candidate.IdempotencyKey, candidate.Fingerprint, receipt.Id AS ExistingId
            INTO #IdempotencyFirst
            FROM Ranked candidate
            LEFT JOIN {table} receipt WITH (UPDLOCK,HOLDLOCK,FORCESEEK)
                ON receipt.OperationName = candidate.OperationName
                AND receipt.ScopeKey = candidate.ScopeKey AND receipt.IdempotencyKey = candidate.IdempotencyKey
            WHERE candidate.Occurrence = 1
            OPTION (LOOP JOIN);

            DECLARE @owned TABLE (Id uniqueidentifier PRIMARY KEY);
            INSERT INTO {table} (Id, OperationName, ScopeKey, IdempotencyKey, Fingerprint, ResultVersion)
            OUTPUT inserted.Id INTO @owned
            SELECT Id, OperationName, ScopeKey, IdempotencyKey, Fingerprint, {IdempotencyCompletion.LegacyResourceVersion}
            FROM #IdempotencyFirst WHERE ExistingId IS NULL;

            SELECT candidate.Ordinal, CONVERT(bit, CASE WHEN owned.Id IS NULL THEN 0 ELSE 1 END) AS Owned,
                receipt.Id, receipt.OperationName, receipt.ScopeKey, receipt.IdempotencyKey, receipt.Fingerprint,
                receipt.ResourceId, receipt.Result, receipt.ResultVersion, receipt.CreatedAtUtc,
                receipt.CompletedAtUtc, receipt.ExpiresAtUtc
            FROM #IdempotencyFirst candidate
            INNER JOIN {table} receipt WITH (FORCESEEK) ON receipt.Id = COALESCE(candidate.ExistingId, candidate.Id)
            LEFT JOIN @owned owned ON owned.Id = receipt.Id
            OPTION (LOOP JOIN);

            DROP TABLE #IdempotencyFirst;
            DROP TABLE #IdempotencyCandidates;
            """, new { json }, transaction.GetDbTransaction(), commandTimeout: db.Database.GetCommandTimeout(),
            cancellationToken: cancellationToken);
        IEnumerable<(int Ordinal, bool Owned, IdempotencyRecord Record)> rows =
            await db.Database.GetDbConnection().QueryAsync<int, bool, IdempotencyRecord, (int, bool, IdempotencyRecord)>(
                command, (ordinal, owned, record) => (ordinal, owned, record), splitOn: "Owned,Id");

        var results = new BusinessIdempotencyResult?[requests.Count];
        foreach ((int ordinal, bool owned, IdempotencyRecord record) in rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if ((uint)ordinal >= (uint)results.Length || results[ordinal] is not null)
            {
                throw new InvalidOperationException("Reservation batch returned invalid ordinal correlation.");
            }

            if (owned)
            {
                db.Set<IdempotencyRecord>().Attach(record);
                results[ordinal] = new OwnedBusinessReservation(new Reservation(record, ReservationState.New, transaction.TransactionId));
                continue;
            }

            BusinessIdempotencyResult existing = InspectCurrent(requests[ordinal], record);
            if (existing.Status == BusinessIdempotencyStatus.Incomplete && FindTrackedRecord(record.Id)?.CompletedAtUtc is not null)
            {
                existing = existing with { StagedIdentity = new IdempotencyIdentity(record.OperationName, record.ScopeKey, record.IdempotencyKey) };
            }
            results[ordinal] = existing;
        }
        return results;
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

        IdempotencyRecord record = FindTrackedRecord(persisted.Id) ?? persisted;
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

    private IdempotencyRecord? FindTrackedRecord(Guid id)
    {
        // SQL has already resolved the authoritative primary key and taken the reservation locks.
        // Look up that exact key in EF's identity map without scanning/detecting every tracked
        // entity. Local.FindEntry never queries SQL. Keep the suppression synchronous and local:
        // staging, release, transaction commit and SaveChanges retain their existing detection.
        ChangeTracker tracker = db.ChangeTracker;
        bool autoDetectChanges = tracker.AutoDetectChangesEnabled;
        try
        {
            tracker.AutoDetectChangesEnabled = false;
            EntityEntry<IdempotencyRecord>? entry = db.Set<IdempotencyRecord>().Local.FindEntry(id);
            // Preserve Local's original exclusion of deleted or detached entities.
            return entry is not null && entry.State is not (EntityState.Deleted or EntityState.Detached)
                ? entry.Entity : null;
        }
        finally
        {
            tracker.AutoDetectChangesEnabled = autoDetectChanges;
        }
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
