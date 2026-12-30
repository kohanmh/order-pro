using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Inbox;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

public static class ModuleMessagingModel
{
    internal const string NonConfirmPendingClaimIndex = "IX_OutboxMessages_NonConfirmPendingClaim";
    private const string EventKindActiveClaimIndex = "IX_OutboxMessages_EventKindActiveClaim";

    public static void ConfigureModuleMessaging(this ModelBuilder builder, string schema) =>
        ConfigureModuleMessaging(builder, schema, useCoveringInboxClaimIndex: false);

    public static void ConfigureModuleMessaging(this ModelBuilder builder, string schema, bool useCoveringInboxClaimIndex) =>
        ConfigureModuleMessaging(builder, schema, useCoveringInboxClaimIndex, useNonConfirmPendingClaimIndex: false);

    public static void ConfigureModuleMessaging(this ModelBuilder builder, string schema, bool useCoveringInboxClaimIndex,
        bool useNonConfirmPendingClaimIndex) => ConfigureModuleMessaging(
            builder, schema, useCoveringInboxClaimIndex, useNonConfirmPendingClaimIndex, useEventKindActiveClaimIndex: false);

    public static void ConfigureModuleMessaging(this ModelBuilder builder, string schema, bool useCoveringInboxClaimIndex,
        bool useNonConfirmPendingClaimIndex, bool useEventKindActiveClaimIndex)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(schema);
        builder.ApplyConfiguration(new InboxMessageConfiguration());
        builder.ApplyConfiguration(new OutboxMessageConfiguration());

        builder.Entity<InboxMessage>(inbox =>
        {
            inbox.ToTable("InboxMessages", schema);
            inbox.Property(row => row.OccurredOnUtc).HasDefaultValueSql("SYSUTCDATETIME()");
            inbox.Property(row => row.MessageId);
            inbox.Property(row => row.EventId);
            inbox.Property(row => row.HandlerKey).HasMaxLength(160);
            inbox.Property(row => row.ContractVersion).HasDefaultValue(1);
            inbox.Property(row => row.PayloadHash).HasMaxLength(64).IsUnicode(false);
            inbox.Property(row => row.SourceModule).HasMaxLength(64);
            inbox.Property(row => row.CorrelationId);
            inbox.Property(row => row.CausationId);
            inbox.Property(row => row.Status).HasColumnType("tinyint");
            inbox.Property(row => row.LeaseId);
            inbox.Property(row => row.LeaseUntilUtc);
            inbox.HasIndex(row => new { row.MessageId, row.HandlerKey }).IsUnique()
                .HasFilter("[MessageId] IS NOT NULL AND [HandlerKey] IS NOT NULL");
            if (useCoveringInboxClaimIndex)
            {
                inbox.HasIndex(row => new { row.NextAttemptAtUtc, row.OccurredOnUtc, row.Id })
                    .IncludeProperties(row => new { row.Status, row.AttemptCount, row.LeaseUntilUtc })
                    .HasFilter("[Status] < 3");
            }
            else
            {
                inbox.HasIndex(row => new { row.Status, row.NextAttemptAtUtc, row.OccurredOnUtc })
                    .HasFilter("[Status] < 3");
            }
        });

        builder.Entity<OutboxMessage>(outbox =>
        {
            outbox.ToTable("OutboxMessages", schema);
            outbox.Property(row => row.OccurredOnUtc).HasDefaultValueSql("SYSUTCDATETIME()");
            outbox.Property(row => row.EventId);
            outbox.Property(row => row.EventKind).HasColumnType("tinyint");
            outbox.Property(row => row.ContractVersion).HasDefaultValue(1);
            outbox.Property(row => row.Headers);
            outbox.Property(row => row.SourceModule).HasMaxLength(64);
            outbox.Property(row => row.TargetModule).HasMaxLength(64);
            outbox.Property(row => row.Destination).HasMaxLength(1_024);
            outbox.Property(row => row.RoutingKey).HasMaxLength(255);
            outbox.Property(row => row.CorrelationId);
            outbox.Property(row => row.CausationId);
            outbox.Property(row => row.ConfirmationMode).HasDefaultValue(OrderPro.BuildingBlocks.Application.EventBus.ConfirmationMode.None);
            outbox.Property(row => row.ConfirmationTimeout).HasDefaultValue(0);
            outbox.Property(row => row.Status).HasColumnType("tinyint");
            outbox.Property(row => row.ConfirmationAttemptCount).HasDefaultValue(0);
            outbox.Property(row => row.PublishedAtUtc);
            outbox.Property(row => row.ConfirmedAtUtc);
            outbox.Property(row => row.LeaseId);
            outbox.Property(row => row.LeaseUntilUtc);
            outbox.HasIndex(row => new { row.Status, row.NextAttemptAtUtc, row.OccurredOnUtc })
                .HasFilter("[Status] IS NOT NULL");
            outbox.HasIndex(row => new { row.NextAttemptAtUtc, row.OccurredOnUtc, row.Id })
                .IncludeProperties(row => new { row.Status, row.EventKind, row.LeaseUntilUtc, row.AttemptCount, row.ConfirmationAttemptCount })
                .HasFilter("[Status] IN (0,1,3,5)");
            if (useNonConfirmPendingClaimIndex)
            {
                outbox.HasIndex(row => new { row.NextAttemptAtUtc, row.OccurredOnUtc, row.Id }, NonConfirmPendingClaimIndex)
                    .IncludeProperties(row => new { row.EventKind, row.AttemptCount, row.LeaseUntilUtc })
                    .HasFilter("[Status] = 0 AND [ConfirmationMode] = 0 AND [EventKind] IN (1,2)");
            }

            if (useEventKindActiveClaimIndex)
            {
                // Prioritized workers seek a distinct EventKind for both fresh and due candidates.
                outbox.HasIndex(row => new { row.EventKind, row.NextAttemptAtUtc, row.OccurredOnUtc, row.Id }, EventKindActiveClaimIndex)
                    .IncludeProperties(row => new { row.Status, row.LeaseUntilUtc, row.AttemptCount, row.ConfirmationAttemptCount })
                    .HasFilter("[Status] IN (0,1,3,5) AND [EventKind] IN (1,2)");
            }
        });

        builder.Entity<IdempotencyRecord>(record =>
        {
            record.ToTable("IdempotencyRecords", schema);
            record.HasKey(row => row.Id);
            record.Property(row => row.OperationName).HasMaxLength(IdempotencyIdentity.MaxOperationLength);
            record.Property(row => row.ScopeKey).HasMaxLength(IdempotencyIdentity.MaxScopeLength);
            record.Property(row => row.IdempotencyKey).HasMaxLength(IdempotencyKey.MaxLength);
            record.Property(row => row.Fingerprint).HasMaxLength(IdempotencyFingerprintCapacity.MaxLength).IsUnicode(false);
            record.Property(row => row.Result).HasMaxLength(IdempotencyCompletion.MaxPayloadLength);
            record.Property(row => row.CreatedAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");
            record.HasIndex(row => new { row.OperationName, row.ScopeKey, row.IdempotencyKey }).IsUnique();
            record.HasIndex(row => row.ExpiresAtUtc).HasFilter("[ExpiresAtUtc] IS NOT NULL");
        });
    }
}
