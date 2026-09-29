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
        builder.HasIndex(item => item.OccurredAtUtc);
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
