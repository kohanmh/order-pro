using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Persistence;

internal sealed class IntelAuditLogConfiguration : IEntityTypeConfiguration<IntelAuditLog>
{
    public void Configure(EntityTypeBuilder<IntelAuditLog> builder)
    {
        builder.ToTable("AuditLogs");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Action).HasMaxLength(80).IsRequired();
        builder.Property(item => item.Subject).HasMaxLength(200).IsRequired();
        builder.Property(item => item.ObjectType).HasMaxLength(64).IsRequired();
        builder.Property(item => item.ObjectId).HasMaxLength(64).IsRequired();
        builder.Property(item => item.DetailJson).HasMaxLength(4000).IsRequired();
    }
}
