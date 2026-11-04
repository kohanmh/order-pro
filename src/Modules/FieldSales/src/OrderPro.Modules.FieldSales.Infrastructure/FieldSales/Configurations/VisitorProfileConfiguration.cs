using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.FieldSales.Domain.Visitors;

namespace OrderPro.Modules.FieldSales.Infrastructure.FieldSales.Configurations;

internal sealed class VisitorProfileConfiguration : IEntityTypeConfiguration<VisitorProfile>
{
    public void Configure(EntityTypeBuilder<VisitorProfile> builder)
    {
        builder.ToTable("VisitorProfiles");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Code).HasMaxLength(32).IsRequired();
        builder.Property(x => x.OutSourceId).HasPrecision(18, 3);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => x.UserId)
            .IsUnique()
            .HasDatabaseName("IX_VisitorProfiles_UserId")
            .IncludeProperties(x => new { x.OutSourceId, x.Code });
        builder.HasIndex(x => x.Code)
            .IsUnique()
            .HasDatabaseName("IX_VisitorProfiles_Code")
            .IncludeProperties(x => new { x.VendorBranchId, x.OutSourceId });
        builder.HasOne(x => x.Supervisor)
            .WithMany()
            .HasForeignKey(x => x.SupervisorId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.SalesLine)
            .WithMany()
            .HasForeignKey(x => x.SalesLineId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
