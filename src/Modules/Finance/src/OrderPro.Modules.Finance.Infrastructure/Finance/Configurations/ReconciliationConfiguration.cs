using OrderPro.Modules.Finance.Domain.ReconciliationRuns;
using OrderPro.Modules.Finance.Domain.ReconciliationRuns.ReconciliationIssues;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Finance.Infrastructure.Finance.Configurations;

internal sealed class ReconciliationRunConfiguration : IEntityTypeConfiguration<ReconciliationRun>
{
    public void Configure(EntityTypeBuilder<ReconciliationRun> builder)
    {
        builder.ToTable("ReconciliationRuns");
        builder.HasKey(x => x.Id);

        builder.Navigation(x => x.Issues).HasField("_issues");
        builder.HasMany(x => x.Issues)
            .WithOne(x => x.Run)
            .HasForeignKey(x => x.RunId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ReconciliationIssueConfiguration : IEntityTypeConfiguration<ReconciliationIssue>
{
    public void Configure(EntityTypeBuilder<ReconciliationIssue> builder)
    {
        builder.ToTable("ReconciliationIssues");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.RunId);
        builder.HasIndex(x => new { x.RunId, x.Status });
        builder.Property(x => x.Scope).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.ResolutionNote).HasMaxLength(2000);
        builder.Property(x => x.RowVersion).IsRowVersion();
    }
}
