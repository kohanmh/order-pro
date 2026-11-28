using OrderPro.Modules.Finance.Domain.CreditAccounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Finance.Infrastructure.Finance.Configurations;

internal sealed class CreditAccountConfiguration : IEntityTypeConfiguration<CreditAccount>
{
    public void Configure(EntityTypeBuilder<CreditAccount> builder)
    {
        builder.ToTable("CreditAccounts");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.AvailableMinorUnits);
        builder.Property(x => x.RowVersion).IsRowVersion();
    }
}
