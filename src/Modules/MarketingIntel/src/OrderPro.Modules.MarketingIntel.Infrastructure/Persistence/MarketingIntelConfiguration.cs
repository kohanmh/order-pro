using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Persistence;

internal sealed class CustomerEventConfiguration : IEntityTypeConfiguration<CustomerEvent>
{
    public void Configure(EntityTypeBuilder<CustomerEvent> builder)
    {
        builder.ToTable("CustomerEvents");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Name).HasMaxLength(120).IsRequired();
        builder.Property(item => item.PayloadJson).HasMaxLength(4000).IsRequired();
        builder.Property(item => item.EventKey).HasMaxLength(64);
        builder.HasIndex(item => item.OccurredAtUtc);
        builder.HasIndex(item => item.EventKey)
            .IsUnique()
            .HasFilter("[EventKey] IS NOT NULL");
    }
}

internal sealed class ConsentRecordConfiguration : IEntityTypeConfiguration<ConsentRecord>
{
    public void Configure(EntityTypeBuilder<ConsentRecord> builder)
    {
        builder.ToTable("ConsentRecords");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Destination).HasMaxLength(200).IsRequired();
        builder.Property(item => item.Purpose).HasConversion<string>().HasMaxLength(32);
        builder.Property(item => item.Channel).HasConversion<string>().HasMaxLength(16);
        builder.Property(item => item.Decision).HasConversion<string>().HasMaxLength(16);
        builder.Ignore(item => item.GrantedAtUtc);
        builder.Ignore(item => item.RevokedAtUtc);
        builder.HasIndex(item => new { item.UserId, item.Purpose, item.Channel })
            .IsUnique()
            .HasFilter("[UserId] IS NOT NULL");
        builder.HasIndex(item => new { item.UserId, item.Channel, item.RecordedAtUtc });
    }
}

internal sealed class KillSwitchConfiguration : IEntityTypeConfiguration<KillSwitch>
{
    public void Configure(EntityTypeBuilder<KillSwitch> builder)
    {
        builder.ToTable("KillSwitches");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Scope).HasConversion<string>().HasMaxLength(16);
        builder.HasIndex(item => item.Scope).IsUnique();
    }
}

internal sealed class BlacklistEntryConfiguration : IEntityTypeConfiguration<BlacklistEntry>
{
    public void Configure(EntityTypeBuilder<BlacklistEntry> builder)
    {
        builder.ToTable("BlacklistEntries");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Destination).HasMaxLength(200).IsRequired();
        builder.Property(item => item.Reason).HasMaxLength(300).IsRequired();
        builder.HasIndex(item => new { item.IsActive, item.UserId });
    }
}

internal sealed class SegmentDefinitionConfiguration : IEntityTypeConfiguration<SegmentDefinition>
{
    public void Configure(EntityTypeBuilder<SegmentDefinition> builder)
    {
        builder.ToTable("Segments");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Name).HasMaxLength(200).IsRequired();
        builder.Property(item => item.RuleJson).HasMaxLength(4000).IsRequired();
    }
}

internal sealed class SegmentMembershipConfiguration : IEntityTypeConfiguration<SegmentMembership>
{
    public void Configure(EntityTypeBuilder<SegmentMembership> builder)
    {
        builder.ToTable("SegmentMemberships");
        builder.HasKey(item => item.Id);
        builder.HasIndex(item => new { item.SegmentId, item.UserId }).IsUnique();
    }
}

internal sealed class IntelCampaignConfiguration : IEntityTypeConfiguration<IntelCampaign>
{
    public void Configure(EntityTypeBuilder<IntelCampaign> builder)
    {
        builder.ToTable("Campaigns");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Title).HasMaxLength(200).IsRequired();
        builder.Property(item => item.Objective).HasMaxLength(255).IsRequired();
        builder.Property(item => item.Channel).HasConversion<string>().HasMaxLength(16);
        builder.Property(item => item.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(item => item.ControlRate).HasPrecision(9, 4);
        builder.Property(item => item.VariantBRate).HasPrecision(9, 4);
        builder.Property(item => item.MessageTitle).HasMaxLength(200).IsRequired();
        builder.Property(item => item.MessageBody).HasMaxLength(4000).IsRequired();
        builder.Property(item => item.VariantBTitle).HasMaxLength(200).IsRequired();
        builder.Property(item => item.VariantBBody).HasMaxLength(4000).IsRequired();
        builder.Property(item => item.LandingUrl).HasMaxLength(500).IsRequired();
        builder.Property(item => item.BudgetLimit).HasPrecision(18, 4);
        builder.Property(item => item.BudgetSpent).HasPrecision(18, 4);
        builder.Property(item => item.CostPerMessage).HasPrecision(18, 4);
        builder.Property(item => item.MinChurnScore).HasPrecision(18, 4);
        builder.Property(item => item.MinPropensityScore).HasPrecision(18, 4);
        builder.Property(item => item.Hypothesis).HasMaxLength(500).IsRequired();
        builder.Property(item => item.KpiName).HasMaxLength(80).IsRequired();
        builder.Property(item => item.ScenarioType).HasMaxLength(64).IsRequired();
    }
}

internal sealed class CampaignAssignmentConfiguration : IEntityTypeConfiguration<CampaignAssignment>
{
    public void Configure(EntityTypeBuilder<CampaignAssignment> builder)
    {
        builder.ToTable("CampaignAssignments");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Variant).HasConversion<string>().HasMaxLength(16);
        builder.Property(item => item.Content).HasConversion<string>().HasMaxLength(8);
        builder.HasIndex(item => new { item.CampaignId, item.UserId }).IsUnique();
    }
}

internal sealed class JourneyDefinitionConfiguration : IEntityTypeConfiguration<JourneyDefinition>
{
    public void Configure(EntityTypeBuilder<JourneyDefinition> builder)
    {
        builder.ToTable("Journeys");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Name).HasMaxLength(200).IsRequired();
        builder.Property(item => item.DefinitionJson).HasMaxLength(8000).IsRequired();
    }
}

internal sealed class ExperimentDefinitionConfiguration : IEntityTypeConfiguration<ExperimentDefinition>
{
    public void Configure(EntityTypeBuilder<ExperimentDefinition> builder)
    {
        builder.ToTable("Experiments");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Name).HasMaxLength(200).IsRequired();
        builder.Property(item => item.Hypothesis).HasMaxLength(500).IsRequired();
        builder.Property(item => item.Status).HasMaxLength(32).IsRequired();
    }
}

internal sealed class CustomerScoreConfiguration : IEntityTypeConfiguration<CustomerScore>
{
    public void Configure(EntityTypeBuilder<CustomerScore> builder)
    {
        builder.ToTable("CustomerScores");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.ScoreName).HasMaxLength(64).IsRequired();
        builder.Property(item => item.Value).HasPrecision(18, 4);
        builder.HasIndex(item => new { item.UserId, item.ScoreName }).IsUnique();
    }
}

internal sealed class ContentDraftConfiguration : IEntityTypeConfiguration<ContentDraft>
{
    public void Configure(EntityTypeBuilder<ContentDraft> builder)
    {
        builder.ToTable("ContentDrafts");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Title).HasMaxLength(200).IsRequired();
        builder.Property(item => item.Body).HasMaxLength(4000).IsRequired();
        builder.HasIndex(item => item.CampaignId);
    }
}

internal sealed class CustomerRfmConfiguration : IEntityTypeConfiguration<CustomerRfm>
{
    public void Configure(EntityTypeBuilder<CustomerRfm> builder)
    {
        builder.ToTable("CustomerRfms");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Monetary).HasPrecision(18, 4);
        builder.Property(item => item.SegmentLabel).HasMaxLength(32).IsRequired();
        builder.HasIndex(item => item.CustomerId).IsUnique();
    }
}

internal sealed class ModelRegistryConfiguration : IEntityTypeConfiguration<ModelRegistry>
{
    public void Configure(EntityTypeBuilder<ModelRegistry> builder)
    {
        builder.ToTable("ModelRegistries");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Name).HasMaxLength(120).IsRequired();
        builder.Property(item => item.Version).HasMaxLength(32).IsRequired();
        builder.Property(item => item.Status).HasMaxLength(32).IsRequired();
        builder.Property(item => item.MetricsJson).HasMaxLength(8000).IsRequired();
        builder.Property(item => item.FeatureSchemaJson).HasMaxLength(8000).IsRequired();
        builder.Property(item => item.Notes).HasMaxLength(500).IsRequired();
        builder.Property(item => item.RowVersion).IsRowVersion();
        builder.HasIndex(item => new { item.Name, item.Version }).IsUnique();
    }
}

internal sealed class OutboundWebhookConfiguration : IEntityTypeConfiguration<OutboundWebhook>
{
    public void Configure(EntityTypeBuilder<OutboundWebhook> builder)
    {
        builder.ToTable("OutboundWebhooks");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Name).HasMaxLength(120).IsRequired();
        builder.Property(item => item.Url).HasMaxLength(500).IsRequired();
        builder.Property(item => item.Secret).HasMaxLength(128).IsRequired();
        builder.Property(item => item.EventsJson).HasMaxLength(2000).IsRequired();
    }
}

internal sealed class ChannelDeliveryLogConfiguration : IEntityTypeConfiguration<ChannelDeliveryLog>
{
    public void Configure(EntityTypeBuilder<ChannelDeliveryLog> builder)
    {
        builder.ToTable("ChannelDeliveryLogs");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Channel).HasConversion<string>().HasMaxLength(16);
        builder.Property(item => item.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(item => item.Provider).HasMaxLength(64).IsRequired();
        builder.Property(item => item.ExternalId).HasMaxLength(128).IsRequired();
        builder.Property(item => item.ErrorCode).HasMaxLength(64).IsRequired();
        builder.HasIndex(item => item.ExternalId);
    }
}

internal sealed class CampaignExecutionConfiguration : IEntityTypeConfiguration<CampaignExecution>
{
    public void Configure(EntityTypeBuilder<CampaignExecution> builder)
    {
        builder.ToTable("CampaignExecutions");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(item => item.SkipReason).HasMaxLength(32).IsRequired();
        builder.HasIndex(item => new { item.CampaignId, item.UserId }).IsUnique();
    }
}

internal sealed class JourneyRunConfiguration : IEntityTypeConfiguration<JourneyRun>
{
    public void Configure(EntityTypeBuilder<JourneyRun> builder)
    {
        builder.ToTable("JourneyRuns");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(item => item.Step).HasMaxLength(64).IsRequired();
        builder.HasIndex(item => new { item.JourneyId, item.UserId });
    }
}

internal sealed class IntelAuditLogConfiguration : IEntityTypeConfiguration<IntelAuditLog>
{
    public void Configure(EntityTypeBuilder<IntelAuditLog> builder)
    {
        builder.ToTable("AuditLogs");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Action).HasMaxLength(80).IsRequired();
        builder.Property(item => item.Subject).HasMaxLength(200).IsRequired();
    }
}

internal sealed class CustomerFeatureSnapshotConfiguration : IEntityTypeConfiguration<CustomerFeatureSnapshot>
{
    public void Configure(EntityTypeBuilder<CustomerFeatureSnapshot> builder)
    {
        builder.ToTable("FeatureSnapshots");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Version).HasMaxLength(32).IsRequired();
        builder.Property(item => item.ValuesJson).HasMaxLength(8000).IsRequired();
        builder.HasIndex(item => item.UserId);
    }
}
