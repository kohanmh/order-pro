using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Dapper;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Outbox;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

// Table identifiers come from the owning EF model and are quoted by the provider.
#pragma warning disable S2077
internal sealed class UnifiedOutboxDispatcher<TDbContext>(
    TDbContext db, IBus bus, ModuleMessagingRoutes routes, ModuleMessagingOptions settings,
    ILogger<UnifiedOutboxDispatcher<TDbContext>> logger) where TDbContext : DbContext
{
    internal async Task<int> DispatchBatchAsync(CancellationToken ct,
        ConfirmationDispatchWindow? window = null, ConfirmationPriority? priority = null)
    {
        string table = MessagingSql.Table<OutboxMessage>(db);
        bool splitClosedClaim = window is not null && db.Model.FindEntityType(typeof(OutboxMessage))!.GetIndexes()
            .Any(index => index.Name == ModuleMessagingModel.NonConfirmPendingClaimIndex);
        const string eligibility = """
            EventKind IN (1,2) AND Status IN (0,1,3,5) AND AttemptCount < @MaxAttempts
              AND (Status<>3 OR ConfirmationAttemptCount<@ConfirmationRetryLimit)
              AND (LeaseUntilUtc IS NULL OR LeaseUntilUtc<=SYSUTCDATETIME())
            """;
        int dispatched = 0;
        bool dedicatedReceipts = settings.ConfirmationReceiptBatchSize > 1 && priority is not null;
        bool batch = settings.ClaimBatchSize > 1 && !dedicatedReceipts;
        // Reserve one second for status work and bound the number of serial publish
        // timeouts that can fit within the shared lease.
        int leaseCapacity = (settings.Delivery.LeaseSeconds - 1) / settings.Delivery.PublishTimeoutSeconds;
        while (dispatched < settings.Delivery.BatchSize)
        {
            int take = Math.Min(Math.Min(settings.ClaimBatchSize, leaseCapacity), settings.Delivery.BatchSize - dispatched);
            var lease = Guid.NewGuid();
            long started = Stopwatch.GetTimestamp();
            List<OutboxWork> claims;
            bool receiptBatch = false;
            await db.Database.OpenConnectionAsync(ct);
            try
            {
                if (window?.ShouldSample == true)
                {
                    await SampleOccupancyAsync(table, window, ct);
                }

                bool closed = window is { CanAdmit: false };
                if (window is { CanAdmit: true })
                {
                    take = Math.Min(take, window.Available);
                }
                // A single remaining slot can use the seek-and-fallback plan.
                // A larger group can skip the ordinary head when all slots prefer receipts.
                bool claimMany = batch && take > 1;
                string allowed = closed && !splitClosedClaim
                    ? eligibility + " AND (Status<>0 OR EventKind<>1 OR ConfirmationMode<>1)"
                    : eligibility;
                string claimHead;
                if (claimMany)
                {
                    claimHead = MessagingSql.BatchClaim(table, allowed, "EventKind=2", priority is not null,
                        closed && splitClosedClaim,
                        preferFullReceiptBatch: priority is not null && take <= priority.Burst - priority.Turn);
                }
                else if (closed && splitClosedClaim)
                {
                    claimHead = MessagingSql.ClosedOutboxClaim(table, eligibility, priority?.PreferReceipt);
                }
                else
                {
                    const string receipts = " AND EventKind=2";
                    const string ordinary = " AND EventKind=1";
                    claimHead = priority?.PreferReceipt switch
                    {
                        true => MessagingSql.FairClaim(table, allowed, receipts, ordinary),
                        false => MessagingSql.FairClaim(table, allowed, ordinary, receipts),
                        null => MessagingSql.FairClaim(table, allowed)
                    };
                }
                try
                {
                    int receiptTake = dedicatedReceipts
                        ? Math.Min(Math.Min(settings.ConfirmationReceiptBatchSize, leaseCapacity),
                            Math.Min(priority!.Burst - priority.Turn, settings.Delivery.BatchSize - dispatched))
                        : 0;
                    if (receiptTake > 1)
                    {
                        string ordinaryEligibility = allowed + " AND EventKind=1";
                        string fallback = closed && splitClosedClaim
                            ? MessagingSql.ClosedOutboxClaim(table, ordinaryEligibility, preferReceipt: null)
                            : MessagingSql.FairClaim(table, ordinaryEligibility);
                        claims = await ClaimAsync(table, MessagingSql.ReceiptBatchClaim(table, eligibility),
                            lease, receiptTake, many: true, priority, ct, fallback);
                        receiptBatch = claims.Count > 1;
                    }
                    else
                    {
                        claims = await ClaimAsync(table, claimHead, lease, take, claimMany, priority, ct);
                    }
                }
                catch
                {
                    // A client-side failure can leave the outcome of an autocommit claim unknown.
                    window?.DiscardUnused();
                    throw;
                }
            }
            finally
            {
                await db.Database.CloseConnectionAsync();
            }

            if (claims.Count == 0)
            {
                window?.DiscardUnused();
                break;
            }

            foreach (OutboxWork claim in claims)
            {
                priority?.Advance();
                if (claim is { EventKind: EventKind.Integration, ConfirmationMode: ConfirmationMode.InboxPersisted,
                    PreviousStatus: OutboxStatus.Pending })
                {
                    window?.Consume();
                }
                RecordClaim(claim);
            }

            string stage = (receiptBatch, batch, claims[0].EventKind) switch
            {
                (true, _, _) => "confirmation.claim_batch",
                (_, true, _) => "outbox.claim_batch",
                (_, _, EventKind.Confirmation) => "confirmation.claim",
                _ => "outbox.claim"
            };
            UnifiedMessagingDiagnostics.RecordStage(routes.Module, stage, started);
            dispatched += claims.Count;

            if (!batch && !receiptBatch)
            {
                if (HasPublishTime(started))
                {
                    await DeliverAsync(table, claims[0], lease, ct);
                }
                else
                {
                    UnifiedMessagingDiagnostics.LeaseLost.Add(1, ModuleTag);
                }
                continue;
            }

            var outcomes = new List<PublishOutcome>(claims.Count);
            bool first = true;
            foreach (OutboxWork claim in claims.OrderBy(item => item.ClaimOrder))
            {
                ct.ThrowIfCancellationRequested();
                bool ownsLease = first || (HasPublishTime(started) && await CanPublishAsync(table, claim.Id, lease, ct));
                first = false;
                if (!ownsLease || !HasPublishTime(started))
                {
                    // This row is left leased for normal recovery. Never send from
                    // a batch tail without the full publish timeout remaining.
                    UnifiedMessagingDiagnostics.LeaseLost.Add(1, ModuleTag);
                    continue;
                }
                outcomes.Add(await PublishOutcomeAsync(claim, ct));
            }
            if (outcomes.Count > 0)
            {
                if (receiptBatch)
                {
                    await WriteReceiptOutcomesAsync(table, lease, outcomes, ct);
                }
                else
                {
                    await WriteOutcomesAsync(table, lease, outcomes, ct);
                }
            }
        }

        return dispatched;
    }

    private async Task<List<OutboxWork>> ClaimAsync(string table, string claimHead, Guid lease, int take,
        bool many, ConfirmationPriority? priority, CancellationToken ct, string? emptyFallback = null)
    {
        string update = ClaimStatement(table, claimHead, many);
        if (emptyFallback is not null)
        {
            // Compile the receipt head independently of the ordinary lane. The
            // fallback uses the same round trip and runs only on an empty receipt claim.
            update += $"""

                IF @@ROWCOUNT=0
                BEGIN
                    {ClaimStatement(table, emptyFallback, many: false)}
                END;
                """;
        }

        var command = new CommandDefinition($"""
            -- A pooled session can retain Serializable from Inbox work. READPAST requires Read Committed here.
            SET TRANSACTION ISOLATION LEVEL READ COMMITTED;
            {update}
            """, new { lease, take, turn = priority?.Turn ?? 0, burst = priority?.Burst ?? 1,
                settings.Delivery.MaxAttempts, settings.Delivery.LeaseSeconds, settings.ConfirmationRetryLimit, settings.FreshHeadStartSeconds },
            cancellationToken: ct);
        if (emptyFallback is null)
        {
            return (await db.Database.GetDbConnection().QueryAsync<OutboxWork>(command)).AsList();
        }

        await using SqlMapper.GridReader results = await db.Database.GetDbConnection().QueryMultipleAsync(command);
        List<OutboxWork> receipts = (await results.ReadAsync<OutboxWork>()).AsList();
        return receipts.Count == 0 && !results.IsConsumed ? (await results.ReadAsync<OutboxWork>()).AsList() : receipts;
    }

    private static string ClaimStatement(string table, string claimHead, bool many)
    {
        string claimOrder = many ? "next.ClaimOrder" : "CONVERT(bigint,1)";
        return $"""
            {claimHead}
            UPDATE delivery SET Status=1, LeaseId=@lease,
                LeaseUntilUtc=DATEADD(second,@LeaseSeconds,SYSUTCDATETIME()),
                LastAttemptAtUtc=SYSUTCDATETIME(), AttemptCount=AttemptCount+1,
                ConfirmationAttemptCount=ConfirmationAttemptCount+CASE WHEN Status=3 THEN 1 ELSE 0 END
            OUTPUT inserted.Id, inserted.EventId, inserted.Type, inserted.Content, inserted.ContractVersion,
                inserted.EventKind, inserted.SourceModule, inserted.TargetModule, inserted.Destination, inserted.RoutingKey,
                inserted.CorrelationId, inserted.CausationId, inserted.Headers, inserted.ConfirmationMode,
                inserted.ConfirmationTimeout, inserted.AttemptCount, deleted.Status AS PreviousStatus, {claimOrder} AS ClaimOrder
            FROM {table} delivery INNER JOIN next_message next ON delivery.Id=next.Id;
            """;
    }

    private async Task<bool> CanPublishAsync(string table, Guid id, Guid lease, CancellationToken ct)
    {
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            return await db.Database.GetDbConnection().ExecuteScalarAsync<bool>(new CommandDefinition($"""
                SET TRANSACTION ISOLATION LEVEL READ COMMITTED;
                SELECT CONVERT(bit,CASE WHEN EXISTS(
                    SELECT 1 FROM {table}
                    WHERE Id=@id AND Status=1 AND LeaseId=@lease
                        AND LeaseUntilUtc>DATEADD(second,@PublishTimeoutSeconds,SYSUTCDATETIME())
                ) THEN 1 ELSE 0 END);
                """, new { id, lease, settings.Delivery.PublishTimeoutSeconds }, cancellationToken: ct));
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    private bool HasPublishTime(long started) => Stopwatch.GetElapsedTime(started) <
        TimeSpan.FromSeconds(settings.Delivery.LeaseSeconds - settings.Delivery.PublishTimeoutSeconds);

    private void RecordClaim(OutboxWork claim)
    {
        string kind = claim.EventKind == EventKind.Confirmation ? "confirmation" : "integration";
        UnifiedMessagingDiagnostics.Claims.Add(1, ModuleTag, new("kind", kind),
            new("state", claim.PreviousStatus == OutboxStatus.Pending ? "new" : "retry"));
        if (claim.PreviousStatus == OutboxStatus.Publishing)
        {
            UnifiedMessagingDiagnostics.LeaseReclaims.Add(1, ModuleTag, new("kind", kind));
        }
        else if (claim.PreviousStatus == OutboxStatus.AwaitingConfirmation)
        {
            UnifiedMessagingDiagnostics.ConfirmationRetries.Add(1, ModuleTag, new("side", "source"));
        }
    }

    private async Task SampleOccupancyAsync(string table, ConfirmationDispatchWindow window, CancellationToken ct)
    {
        int limit = settings.ConfirmationInFlightLimit;
        try
        {
            // Both the versioned statement and the locked fallback see a coherent count.
            // Seek the active status ranges rather than walking retained deliveries.
            int occupied = await db.Database.GetDbConnection().ExecuteScalarAsync<int>(new CommandDefinition($"""
                SET TRANSACTION ISOLATION LEVEL READ COMMITTED;
                DECLARE @occupied int, @versioned bit=0;
                IF EXISTS (SELECT 1 FROM sys.databases WHERE database_id=DB_ID() AND snapshot_isolation_state=1)
                BEGIN
                    BEGIN TRY
                        SET TRANSACTION ISOLATION LEVEL SNAPSHOT;
                        {CountOccupancy(table, "FORCESEEK")}
                        SET @versioned=1;
                    END TRY
                    BEGIN CATCH
                        -- The database option may have changed after the capability check.
                        IF ERROR_NUMBER()<>3952 THROW;
                    END CATCH;
                    SET TRANSACTION ISOLATION LEVEL READ COMMITTED;
                END;
                IF @versioned=0
                BEGIN
                    {CountOccupancy(table, "FORCESEEK, HOLDLOCK")}
                END;
                SELECT @occupied;
                """, new { limit }, cancellationToken: ct));
            window.Refill(limit, occupied);
            UnifiedMessagingDiagnostics.ConfirmationOccupancy.Record(occupied, ModuleTag);
        }
        catch (Exception exception) when (!ct.IsCancellationRequested && PersistenceExceptionClassifier.IsDeadlockVictim(exception))
        {
            // Skip admitting fresh work on this sample. The existing claim still runs for
            // receipts, recovery and work with no confirmation requirement.
            window.Refill(limit, limit);
            UnifiedMessagingDiagnostics.Retries.Add(1, ModuleTag, new("kind", "confirmation_admission_sql_deadlock"));
        }
    }

    private static string CountOccupancy(string table, string hints) => $"""
        /* unified-admission-sample */
        SELECT @occupied=COUNT(*) FROM (
            SELECT TOP (@limit) Id FROM (
                -- AwaitingConfirmation is written only after publishing a confirmation-required
                -- integration delivery. Status alone lets the existing index cover this range.
                SELECT Id FROM {table} WITH ({hints}) WHERE Status=3
                UNION ALL
                SELECT Id FROM {table} WITH ({hints})
                WHERE Status IN (1,5) AND EventKind=1 AND ConfirmationMode=1
            ) active
        ) outstanding OPTION (MAXDOP 1);
        """;

    private async Task<PublishOutcome> PublishOutcomeAsync(OutboxWork claim, CancellationToken ct)
    {
        string? failure = null;
        bool exhausted = false;
        long publishStarted = Stopwatch.GetTimestamp();
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(settings.Delivery.PublishTimeoutSeconds));
            await PublishAsync(claim, timeout.Token);
        }
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
            failure = exception.GetType().Name;
            exhausted = exception is JsonException or UriFormatException || claim.AttemptCount >= settings.Delivery.MaxAttempts;
        }

        finally
        {
            UnifiedMessagingDiagnostics.RecordStage(routes.Module,
                claim.EventKind == EventKind.Confirmation ? "confirmation.publish" : "outbox.publish", publishStarted);
        }

        if (failure is not null && logger.IsEnabled(LogLevel.Warning))
        {
            logger.LogWarning("Outbox {Module} failed for message {MessageId}. Type: {Failure}", routes.Module, claim.Id, failure);
        }
        return new PublishOutcome(claim, failure, exhausted, Stopwatch.GetTimestamp());
    }

    private async Task DeliverAsync(string table, OutboxWork claim, Guid lease, CancellationToken ct)
    {
        PublishOutcome outcome = await PublishOutcomeAsync(claim, ct);
        string? failure = outcome.Failure;
        bool exhausted = outcome.Exhausted;

        long statusStarted = Stopwatch.GetTimestamp();
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            long? elapsed = await db.Database.GetDbConnection().QuerySingleOrDefaultAsync<long?>(new CommandDefinition($"""
                UPDATE {table}
                SET Status=CASE WHEN @failure IS NULL THEN CASE WHEN ConfirmationMode=1 THEN 3 ELSE 2 END
                                WHEN @exhausted=1 THEN 6 ELSE 5 END,
                    AttemptCount=CASE WHEN @failure IS NULL AND ConfirmationMode=1 THEN 0 ELSE AttemptCount END,
                    PublishedAtUtc=CASE WHEN @failure IS NULL THEN COALESCE(PublishedAtUtc,SYSUTCDATETIME()) ELSE PublishedAtUtc END,
                    ProcessedOnUtc=CASE WHEN @failure IS NULL AND ConfirmationMode=0 THEN SYSUTCDATETIME() ELSE ProcessedOnUtc END,
                    NextAttemptAtUtc=CASE WHEN @failure IS NULL AND ConfirmationMode=1 THEN DATEADD(second,ConfirmationTimeout,SYSUTCDATETIME())
                                          WHEN @failure IS NOT NULL AND @exhausted=0 THEN DATEADD(millisecond,@delay,SYSUTCDATETIME()) END,
                    DeadLetteredAtUtc=CASE WHEN @exhausted=1 THEN SYSUTCDATETIME() ELSE DeadLetteredAtUtc END,
                    Error=@failure, LeaseId=NULL, LeaseUntilUtc=NULL
                OUTPUT DATEDIFF_BIG(millisecond,inserted.OccurredOnUtc,SYSUTCDATETIME())
                WHERE Id=@Id AND Status=1 AND LeaseId=@lease AND LeaseUntilUtc>SYSUTCDATETIME();
                """, new { claim.Id, lease, failure, exhausted, delay = settings.Delivery.RetryDelay(claim.AttemptCount) },
                cancellationToken: ct));

            if (elapsed is long duration)
            {
                if (failure is null)
                {
                    UnifiedMessagingDiagnostics.DeliveryLatency.Record(Math.Max(duration, 0), ModuleTag);
                }
                else if (exhausted)
                {
                    UnifiedMessagingDiagnostics.DeadLetters.Add(1, ModuleTag,
                        new("kind", claim.EventKind == EventKind.Confirmation ? "confirmation" : "integration"));
                }
                else
                {
                    UnifiedMessagingDiagnostics.Retries.Add(1, ModuleTag);
                    UnifiedMessagingDiagnostics.TransportRetries.Add(1, ModuleTag,
                        new("kind", claim.EventKind == EventKind.Confirmation ? "confirmation" : "integration"));
                }
            }
            else
            {
                OutboxStatus? status = await db.Database.GetDbConnection().QuerySingleOrDefaultAsync<OutboxStatus?>(
                    new CommandDefinition($"SELECT Status FROM {table} WHERE Id=@Id", new { claim.Id }, cancellationToken: ct));

                if (status == OutboxStatus.Confirmed)
                {
                    UnifiedMessagingDiagnostics.AcknowledgedPublishRaces.Add(1, ModuleTag);
                }
                else
                {
                    UnifiedMessagingDiagnostics.LeaseLost.Add(1, ModuleTag);
                }
            }
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
            UnifiedMessagingDiagnostics.RecordStage(routes.Module,
                claim.EventKind == EventKind.Confirmation ? "confirmation.publish_status" : "outbox.publish_status", statusStarted);
        }
    }

    private async Task WriteReceiptOutcomesAsync(string table, Guid lease, List<PublishOutcome> outcomes, CancellationToken ct)
    {
        long started = Stopwatch.GetTimestamp();
        var parameters = new DynamicParameters(new { lease });
        string[] values = new string[outcomes.Count];
        for (int index = 0; index < outcomes.Count; index++)
        {
            PublishOutcome outcome = outcomes[index];
            parameters.Add($"id{index}", outcome.Claim.Id);
            parameters.Add($"failure{index}", outcome.Failure, System.Data.DbType.String, size: 200);
            parameters.Add($"exhausted{index}", outcome.Exhausted);
            parameters.Add($"delay{index}", settings.Delivery.RetryDelay(outcome.Claim.AttemptCount));
            parameters.Add($"age{index}", (int)Stopwatch.GetElapsedTime(outcome.CompletedAt, started).TotalMilliseconds);
            values[index] = $"(@id{index},@failure{index},@exhausted{index},@delay{index},@age{index})";
        }

        await db.Database.OpenConnectionAsync(ct);
        try
        {
            List<OutcomeWrite> written = (await db.Database.GetDbConnection().QueryAsync<OutcomeWrite>(new CommandDefinition($"""
                SET TRANSACTION ISOLATION LEVEL READ COMMITTED;
                DECLARE @now datetime2=SYSUTCDATETIME();
                UPDATE delivery
                SET Status=CASE WHEN outcome.Failure IS NULL THEN 2 WHEN outcome.Exhausted=1 THEN 6 ELSE 5 END,
                    PublishedAtUtc=CASE WHEN outcome.Failure IS NULL THEN COALESCE(PublishedAtUtc,finished.At) ELSE PublishedAtUtc END,
                    ProcessedOnUtc=CASE WHEN outcome.Failure IS NULL THEN finished.At ELSE ProcessedOnUtc END,
                    NextAttemptAtUtc=CASE WHEN outcome.Failure IS NOT NULL AND outcome.Exhausted=0
                        THEN DATEADD(millisecond,outcome.Delay,finished.At) END,
                    DeadLetteredAtUtc=CASE WHEN outcome.Exhausted=1 THEN finished.At ELSE DeadLetteredAtUtc END,
                    Error=outcome.Failure,LeaseId=NULL,LeaseUntilUtc=NULL
                OUTPUT inserted.Id,DATEDIFF_BIG(millisecond,inserted.OccurredOnUtc,@now) AS Elapsed,inserted.Status
                FROM {table} delivery JOIN (VALUES {string.Join(",", values)}) outcome(Id,Failure,Exhausted,Delay,Age) ON outcome.Id=delivery.Id
                CROSS APPLY (VALUES(DATEADD(millisecond,-outcome.Age,@now))) finished(At)
                WHERE delivery.EventKind=2 AND delivery.Status=1
                    AND delivery.LeaseId=@lease AND delivery.LeaseUntilUtc>SYSUTCDATETIME();
                """, parameters, cancellationToken: ct))).AsList();
            var byId = written.ToDictionary(item => item.Id);
            foreach (PublishOutcome outcome in outcomes)
            {
                RecordOutcome(outcome, byId.GetValueOrDefault(outcome.Claim.Id)
                    ?? new OutcomeWrite(outcome.Claim.Id, null, null));
            }
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
            UnifiedMessagingDiagnostics.RecordStage(routes.Module, "confirmation.publish_status_batch", started);
        }
    }

    private async Task WriteOutcomesAsync(string table, Guid lease, List<PublishOutcome> outcomes, CancellationToken ct)
    {
        long started = Stopwatch.GetTimestamp();
        string payload = JsonSerializer.Serialize(outcomes.Select(outcome => new
        {
            outcome.Claim.Id, outcome.Failure, outcome.Exhausted,
            Delay = outcome.Failure is null ? 0 : settings.Delivery.RetryDelay(outcome.Claim.AttemptCount),
            Age = (int)Stopwatch.GetElapsedTime(outcome.CompletedAt, started).TotalMilliseconds
        }));
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            List<OutcomeWrite> written = (await db.Database.GetDbConnection().QueryAsync<OutcomeWrite>(new CommandDefinition($"""
                SET TRANSACTION ISOLATION LEVEL READ COMMITTED;
                DECLARE @now datetime2=SYSUTCDATETIME();
                DECLARE @written table (Id uniqueidentifier PRIMARY KEY, Elapsed bigint NOT NULL);
                DECLARE @outcomes table (Id uniqueidentifier PRIMARY KEY, Failure nvarchar(200), Exhausted bit, Delay int, Age int);
                INSERT @outcomes SELECT Id,Failure,Exhausted,Delay,Age FROM OPENJSON(@payload)
                WITH (Id uniqueidentifier, Failure nvarchar(200), Exhausted bit, Delay int, Age int);

                UPDATE delivery
                SET Status=CASE WHEN outcome.Failure IS NULL THEN CASE WHEN ConfirmationMode=1 THEN 3 ELSE 2 END
                                WHEN outcome.Exhausted=1 THEN 6 ELSE 5 END,
                    AttemptCount=CASE WHEN outcome.Failure IS NULL AND ConfirmationMode=1 THEN 0 ELSE AttemptCount END,
                    PublishedAtUtc=CASE WHEN outcome.Failure IS NULL THEN COALESCE(PublishedAtUtc,finished.At) ELSE PublishedAtUtc END,
                    ProcessedOnUtc=CASE WHEN outcome.Failure IS NULL AND ConfirmationMode=0 THEN finished.At ELSE ProcessedOnUtc END,
                    NextAttemptAtUtc=CASE WHEN outcome.Failure IS NULL AND ConfirmationMode=1 THEN DATEADD(second,ConfirmationTimeout,finished.At)
                                          WHEN outcome.Failure IS NOT NULL AND outcome.Exhausted=0 THEN DATEADD(millisecond,outcome.Delay,finished.At) END,
                    DeadLetteredAtUtc=CASE WHEN outcome.Exhausted=1 THEN finished.At ELSE DeadLetteredAtUtc END,
                    Error=outcome.Failure,LeaseId=NULL,LeaseUntilUtc=NULL
                OUTPUT inserted.Id,DATEDIFF_BIG(millisecond,inserted.OccurredOnUtc,@now) INTO @written
                FROM {table} delivery JOIN @outcomes outcome ON outcome.Id=delivery.Id
                CROSS APPLY (VALUES(DATEADD(millisecond,-outcome.Age,@now))) finished(At)
                WHERE delivery.Status=1 AND delivery.LeaseId=@lease AND delivery.LeaseUntilUtc>SYSUTCDATETIME();

                SELECT outcome.Id,written.Elapsed,delivery.Status FROM @outcomes outcome
                LEFT JOIN @written written ON written.Id=outcome.Id
                LEFT JOIN {table} delivery ON delivery.Id=outcome.Id;
                """, new { payload, lease }, cancellationToken: ct))).AsList();

            var byId = written.ToDictionary(item => item.Id);
            foreach (PublishOutcome outcome in outcomes)
            {
                RecordOutcome(outcome, byId[outcome.Claim.Id]);
            }
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
            UnifiedMessagingDiagnostics.RecordStage(routes.Module, "outbox.publish_status_batch", started);
        }
    }

    private void RecordOutcome(PublishOutcome outcome, OutcomeWrite write)
    {
        if (write.Elapsed is not long duration)
        {
            if (write.Status == OutboxStatus.Confirmed)
            {
                UnifiedMessagingDiagnostics.AcknowledgedPublishRaces.Add(1, ModuleTag);
            }
            else
            {
                UnifiedMessagingDiagnostics.LeaseLost.Add(1, ModuleTag);
            }
        }
        else if (outcome.Failure is null)
        {
            UnifiedMessagingDiagnostics.DeliveryLatency.Record(Math.Max(duration, 0), ModuleTag);
        }
        else
        {
            string kind = outcome.Claim.EventKind == EventKind.Confirmation ? "confirmation" : "integration";
            if (outcome.Exhausted)
            {
                UnifiedMessagingDiagnostics.DeadLetters.Add(1, ModuleTag, new("kind", kind));
            }
            else
            {
                UnifiedMessagingDiagnostics.Retries.Add(1, ModuleTag);
                UnifiedMessagingDiagnostics.TransportRetries.Add(1, ModuleTag, new("kind", kind));
            }
        }
    }

    private async Task PublishAsync(OutboxWork claim, CancellationToken ct)
    {
        if (claim.SourceModule != routes.Module || claim.Id == Guid.Empty || claim.EventId == Guid.Empty)
        {
            throw new JsonException("Invalid stored outbox identity.");
        }

        JsonSerializerOptions serializer = ModuleOutboxContracts.Serializer;
        Dictionary<string, string>? headers = claim.Headers is null ? null : JsonSerializer.Deserialize<Dictionary<string, string>>(claim.Headers, serializer);
        if (claim.TargetModule is string target)
        {
            if (claim.Destination != $"queue:{ModuleMessagingRoutes.Queue(ModuleMessagingRoutes.ValidateModule(target))}"
                || (claim.EventKind == EventKind.Integration && !routes.Outbound.ContainsKey((claim.Type, claim.ContractVersion)))
                || (claim.EventKind == EventKind.Confirmation && (claim.Type != ModuleMessagingRoutes.ConfirmationContract
                    || claim.ConfirmationMode != ConfirmationMode.None)))
            {
                throw new JsonException("Unregistered routed message.");
            }

            var envelope = new ModuleMessageEnvelope(claim.Id, claim.EventId, routes.Module, target, claim.Type,
                claim.ContractVersion, claim.Content, claim.ConfirmationMode, claim.CorrelationId, claim.CausationId);
            ISendEndpoint endpoint = await bus.GetSendEndpoint(new Uri(claim.Destination)).WaitAsync(ct);
            await endpoint.Send(envelope, Pipe.Execute<SendContext<ModuleMessageEnvelope>>(send => SetMetadata(send, claim, headers)), ct);
            return;
        }

        if (claim.EventKind != EventKind.Integration || claim.ConfirmationMode != ConfirmationMode.None
            || !routes.Outbound.TryGetValue((claim.Type, claim.ContractVersion), out Type? contract))
        {
            throw new JsonException("Unregistered direct publication type.");
        }

        object? body = JsonSerializer.Deserialize(claim.Content, contract, serializer);
        if (body is not IIntegrationEvent message || message.Id != claim.EventId)
        {
            throw new JsonException("Invalid stored event body.");
        }

        await bus.Publish(body, contract, Pipe.Execute<PublishContext>(send =>
        {
            SetMetadata(send, claim, headers);
            send.Headers.Set(ModuleMessagingRoutes.ContractVersionHeader, claim.ContractVersion.ToString(CultureInfo.InvariantCulture));
            send.Headers.Set(ModuleMessagingRoutes.SourceModuleHeader, claim.SourceModule);
        }), ct);
    }

    private static void SetMetadata(SendContext send, OutboxWork claim, Dictionary<string, string>? headers)
    {
        send.MessageId = claim.Id;
        send.CorrelationId = claim.CorrelationId;
        send.InitiatorId = claim.CausationId;
        if (send.TryGetPayload<RabbitMqSendContext>(out RabbitMqSendContext? rabbit) && claim.TargetModule is not null)
        {
            rabbit.Mandatory = true;
        }

        if (claim.RoutingKey is not null)
        {
            send.SetRoutingKey(claim.RoutingKey);
        }

        if (headers is not null)
        {
            foreach ((string key, string value) in headers)
            {
                if (string.Equals(key, ModuleMessagingRoutes.ContractVersionHeader, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(key, ModuleMessagingRoutes.SourceModuleHeader, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                send.Headers.Set(key, value);
            }
        }
    }

    private KeyValuePair<string, object?> ModuleTag => new("module", routes.Module);

    private sealed record OutboxWork(Guid Id, Guid EventId, string Type, string Content, int ContractVersion,
        EventKind EventKind, string SourceModule, string? TargetModule, string? Destination, string? RoutingKey,
        Guid? CorrelationId, Guid? CausationId, string? Headers, ConfirmationMode ConfirmationMode,
        int ConfirmationTimeout, int AttemptCount, OutboxStatus PreviousStatus, long ClaimOrder);
    private sealed record PublishOutcome(OutboxWork Claim, string? Failure, bool Exhausted, long CompletedAt);
    private sealed record OutcomeWrite(Guid Id, long? Elapsed, OutboxStatus? Status);
}
#pragma warning restore S2077
