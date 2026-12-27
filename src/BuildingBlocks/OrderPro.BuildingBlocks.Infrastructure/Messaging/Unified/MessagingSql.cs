using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

internal static class MessagingSql
{
    internal static string Table<TEntity>(DbContext context) where TEntity : class
    {
        IEntityType entity = context.Model.FindEntityType(typeof(TEntity))
            ?? throw new InvalidOperationException("Module messaging has no mapping in the owning DbContext.");
        return context.GetService<ISqlGenerationHelper>().DelimitIdentifier(entity.GetTableName()!, entity.GetSchema());
    }

    // Only the oldest row from each lane competes. An optional fresh head start is finite:
    // arrivals after that window cannot overtake an already due delivery.
    internal static string FairClaim(string table, string eligibility) => $"""
        ;WITH fresh AS (
            SELECT TOP(1) Id, OccurredOnUtc FROM {table} WITH (UPDLOCK, READPAST, READCOMMITTEDLOCK)
            WHERE {eligibility} AND NextAttemptAtUtc IS NULL
            ORDER BY OccurredOnUtc, Id
        ), scheduled AS (
            SELECT TOP(1) Id, OccurredOnUtc, NextAttemptAtUtc
            FROM {table} WITH (UPDLOCK, READPAST, READCOMMITTEDLOCK)
            WHERE {eligibility} AND NextAttemptAtUtc <= SYSUTCDATETIME()
            ORDER BY NextAttemptAtUtc, OccurredOnUtc, Id
        ), next_message AS (
            SELECT TOP(1) Id FROM (
                SELECT Id, OccurredOnUtc, DATEADD(second, -@FreshHeadStartSeconds, OccurredOnUtc) AS ReadyAt FROM fresh
                UNION ALL
                SELECT Id, OccurredOnUtc, NextAttemptAtUtc FROM scheduled
            ) candidates
            ORDER BY ReadyAt, OccurredOnUtc, Id
        )
        """;

    internal static string FairClaim(string table, string eligibility, string preferred, string alternate) =>
        PrioritizedClaim(Choose(table, eligibility + preferred),
            Choose(table, eligibility + alternate + " AND first_choice.Id IS NULL"));

    internal static string ClosedOutboxClaim(string table, string eligibility, bool? preferReceipt) => preferReceipt switch
    {
        true => PrioritizedClaim(ChooseClosedOutbox(table, eligibility + " AND EventKind=2"),
            ChooseClosedOutbox(table, eligibility + " AND EventKind=1 AND first_choice.Id IS NULL")),
        false => PrioritizedClaim(ChooseClosedOutbox(table, eligibility + " AND EventKind=1"),
            ChooseClosedOutbox(table, eligibility + " AND EventKind=2 AND first_choice.Id IS NULL")),
        null => $";WITH next_message AS ({ChooseClosedOutbox(table, eligibility)})"
    };

    internal static string BatchClaim(string table, string eligibility, string receiptPredicate, bool prioritized,
        bool closedIndexed = false, bool preferFullReceiptBatch = false)
    {
        string CandidateClass(string predicate)
        {
            if (!closedIndexed)
            {
                return BatchLanes(table, predicate, recovery: false);
            }

            return BatchLanes(table, predicate + " AND Status=0 AND ConfirmationMode=0", recovery: false)
                + " UNION ALL " + BatchLanes(table, predicate + " AND Status IN (1,3,5)", recovery: true);
        }

        if (!prioritized)
        {
            return $"""
                ;WITH next_message AS (
                    SELECT TOP(@take) Id, ROW_NUMBER() OVER (ORDER BY ReadyAt,OccurredOnUtc,Id) AS ClaimOrder
                    FROM ({CandidateClass(eligibility)}) candidates ORDER BY ReadyAt,OccurredOnUtc,Id
                )
                """;
        }

        string receiptCandidates = CandidateClass(eligibility + $" AND ({receiptPredicate})");
        string ordinaryCandidates = CandidateClass(eligibility + $" AND NOT ({receiptPredicate})");
        if (preferFullReceiptBatch)
        {
            return ReceiptBatchWithFallback(receiptCandidates, ordinaryCandidates);
        }

        // Assign each class its positions in the lane's cyclic schedule. Missing
        // positions are skipped, so either class can use all of an otherwise empty batch.
        return $"""
            ;WITH candidates AS (
                SELECT *, 1 AS Receipt FROM ({receiptCandidates}) receipts
                UNION ALL
                SELECT *, 0 AS Receipt FROM ({ordinaryCandidates}) ordinary
            ), ranked AS (
                SELECT *, ROW_NUMBER() OVER (PARTITION BY Receipt ORDER BY ReadyAt,OccurredOnUtc,Id)-1 AS ClassOffset
                FROM candidates
            ), positions AS (
                SELECT Id, ReadyAt, OccurredOnUtc,
                    CASE WHEN Receipt=1 THEN
                        ((ClassOffset+@turn)/@burst)*(@burst+1)+(ClassOffset+@turn)%@burst-@turn
                    ELSE ClassOffset*(@burst+1)+@burst-@turn END AS Position
                FROM ranked
            ), next_message AS (
                SELECT TOP(@take) Id,ROW_NUMBER() OVER (ORDER BY Position,ReadyAt,OccurredOnUtc,Id) AS ClaimOrder
                FROM positions ORDER BY Position,ReadyAt,OccurredOnUtc,Id
            )
            """;
    }

    // Every requested slot prefers a receipt. Only the first preferred row can
    // drive a fallback, and only if the bounded preferred head leaves space.
    // The anchor also allows the fallback when the receipt head is empty.
    private static string ReceiptBatchWithFallback(string receipts, string ordinary) => $"""
        ;WITH preferred AS (
            SELECT candidate.Id,
                ROW_NUMBER() OVER (ORDER BY candidate.ReadyAt,candidate.OccurredOnUtc,candidate.Id) AS ClaimOrder,
                COUNT_BIG(candidate.Id) OVER () AS Available
            FROM (VALUES (0)) anchor(dummy)
            OUTER APPLY (
                SELECT TOP(@take) Id,ReadyAt,OccurredOnUtc
                FROM ({receipts}) head
                ORDER BY ReadyAt,OccurredOnUtc,Id
            ) candidate
        ), next_message AS (
            SELECT message.Id,message.ClaimOrder
            FROM preferred
            OUTER APPLY (
                SELECT TOP(CASE WHEN preferred.ClaimOrder=1 THEN @take-preferred.Available ELSE 0 END)
                    Id,ROW_NUMBER() OVER (ORDER BY ReadyAt,OccurredOnUtc,Id) AS ClaimOrder
                FROM ({ordinary}) head
                ORDER BY ReadyAt,OccurredOnUtc,Id
            ) fallback
            CROSS APPLY (
                SELECT preferred.Id,preferred.ClaimOrder
                WHERE fallback.ClaimOrder IS NULL OR fallback.ClaimOrder=1
                UNION ALL
                SELECT fallback.Id,preferred.Available+fallback.ClaimOrder
                WHERE fallback.Id IS NOT NULL
            ) message
            WHERE message.Id IS NOT NULL
        )
        """;

    internal static string ReceiptBatchClaim(string table, string eligibility) => $"""
        ;WITH next_message AS (
            SELECT TOP(@take) Id,ROW_NUMBER() OVER (ORDER BY ReadyAt,OccurredOnUtc,Id) AS ClaimOrder
            FROM ({BatchLanes(table, eligibility + " AND EventKind=2", recovery: false)}) receipt_heads
            ORDER BY ReadyAt,OccurredOnUtc,Id
        )
        """;

    private static string BatchLanes(string table, string eligibility, bool recovery) =>
        ClosedLane(table, eligibility, fresh: true, recovery, "@take") + " UNION ALL "
        + ClosedLane(table, eligibility, fresh: false, recovery, "@take");

    private static string PrioritizedClaim(string preferred, string alternate) => $"""
        ;WITH next_message AS (
            SELECT COALESCE(first_choice.Id, second_choice.Id) AS Id
            FROM (VALUES (0)) anchor(dummy)
            OUTER APPLY ({preferred}) first_choice
            OUTER APPLY ({alternate}) second_choice
        )
        """;

    private static string ChooseClosedOutbox(string table, string eligibility) => $"""
        /* closed-confirmation-window-claim */
        SELECT TOP(1) Id FROM (
            {ClosedLane(table, eligibility + " AND Status=0 AND ConfirmationMode=0", fresh: true, recovery: false)}
            UNION ALL
            {ClosedLane(table, eligibility + " AND Status=0 AND ConfirmationMode=0", fresh: false, recovery: false)}
            UNION ALL
            {ClosedLane(table, eligibility + " AND Status IN (1,3,5)", fresh: true, recovery: true)}
            UNION ALL
            {ClosedLane(table, eligibility + " AND Status IN (1,3,5)", fresh: false, recovery: true)}
        ) candidates ORDER BY ReadyAt, OccurredOnUtc, Id
        """;

    private static string ClosedLane(string table, string eligibility, bool fresh, bool recovery, string take = "1")
    {
        string timeFilter = fresh ? "NextAttemptAtUtc IS NULL" : "NextAttemptAtUtc <= SYSUTCDATETIME()";
        string readyAt = fresh ? "DATEADD(second,-@FreshHeadStartSeconds,OccurredOnUtc)" : "NextAttemptAtUtc";
        string order = fresh ? "OccurredOnUtc, Id" : "NextAttemptAtUtc, OccurredOnUtc, Id";
        // A time-first seek can walk the entire blocked Pending range while finding no recovery.
        // Limit recovery to its three status ranges using the existing status-first index.
        string recoveryHint = recovery
            ? ", INDEX([IX_OutboxMessages_Status_NextAttemptAtUtc_OccurredOnUtc]), FORCESEEK"
            : "";
        return $"""
            SELECT Id, OccurredOnUtc, {readyAt} AS ReadyAt FROM (
                SELECT TOP({take}) Id, OccurredOnUtc, NextAttemptAtUtc
                FROM {table} WITH (UPDLOCK, READPAST, READCOMMITTEDLOCK{recoveryHint})
                WHERE {eligibility} AND {timeFilter}
                ORDER BY {order}
            ) lane
            """;
    }

    // The fallback's two seeks both depend on an empty first choice. Neither lane
    // acquires candidates from the other class while its own choice is available.
    private static string Choose(string table, string eligibility) => $"""
        SELECT TOP(1) Id FROM (
            SELECT Id, OccurredOnUtc, DATEADD(second, -@FreshHeadStartSeconds, OccurredOnUtc) AS ReadyAt
            FROM (
                SELECT TOP(1) Id, OccurredOnUtc FROM {table} WITH (UPDLOCK, READPAST, READCOMMITTEDLOCK)
                WHERE {eligibility} AND NextAttemptAtUtc IS NULL
                ORDER BY OccurredOnUtc, Id
            ) fresh
            UNION ALL
            SELECT Id, OccurredOnUtc, NextAttemptAtUtc FROM (
                SELECT TOP(1) Id, OccurredOnUtc, NextAttemptAtUtc FROM {table} WITH (UPDLOCK, READPAST, READCOMMITTEDLOCK)
                WHERE {eligibility} AND NextAttemptAtUtc <= SYSUTCDATETIME()
                ORDER BY NextAttemptAtUtc, OccurredOnUtc, Id
            ) scheduled
        ) candidates ORDER BY ReadyAt, OccurredOnUtc, Id
        """;
}
