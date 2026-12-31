using System.Reflection;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Identity.Infrastructure.Database;

namespace OrderPro.Modules.Identity.ArchitectureTests.Domain;

public sealed class IdentityDomainPersistenceTests
{
    [Fact]
    public void Declared_dbsets_removed_without_changing_persisted_model()
    {
        DbContextOptions<IdentityDbContext> options = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseSqlServer("Server=unused;Database=fixture;User ID=reader;Password=unused")
            .Options;
        using IdentityDbContext context = new(options);
        Assert.DoesNotContain(typeof(IdentityDbContext).GetProperties(BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance),
            property => property.PropertyType.IsGenericType && property.PropertyType.GetGenericTypeDefinition() == typeof(DbSet<>));
        Assert.False(context.Database.HasPendingModelChanges());
    }

    [Fact]
    public void Direct_save_overloads_are_denied_by_module_context()
    {
        DbContextOptions<IdentityDbContext> options = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseSqlServer("Server=unused;Database=fixture;User ID=reader;Password=unused")
            .Options;
        using IdentityDbContext context = new(options);
        Assert.IsAssignableFrom<OrderPro.BuildingBlocks.Infrastructure.Data.ModuleDbContext>(context);
        Assert.Throws<InvalidOperationException>(() => context.SaveChanges());
        Assert.Throws<InvalidOperationException>(() => context.SaveChanges(false));
        Assert.Throws<InvalidOperationException>(() => { _ = context.SaveChangesAsync(TestContext.Current.CancellationToken); });
        Assert.Throws<InvalidOperationException>(() => { _ = context.SaveChangesAsync(false, TestContext.Current.CancellationToken); });
    }
}
