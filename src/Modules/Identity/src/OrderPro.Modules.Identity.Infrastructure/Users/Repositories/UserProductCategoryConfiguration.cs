using OrderPro.Modules.Identity.Domain.Users.UserProductCategories;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Identity.Infrastructure.Users.Repositories;

internal sealed class UserProductCategoryConfiguration : IEntityTypeConfiguration<UserProductCategory>
{
    public void Configure(EntityTypeBuilder<UserProductCategory> builder)
    {
        builder.ToTable("UserProductCategories");
        builder.HasKey(link => new { link.UserId, link.CategoryId });
    }
}
