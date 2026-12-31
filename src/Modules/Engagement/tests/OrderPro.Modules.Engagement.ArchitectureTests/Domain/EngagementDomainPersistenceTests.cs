using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Bootstrapper;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.DiscountUsages;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Engagement.Infrastructure.Database;

namespace OrderPro.Modules.Engagement.ArchitectureTests.Domain;

public sealed class EngagementDomainPersistenceTests
{
    [Fact]
    public void Explicit_dbsets_removed_without_changing_existing_model()
    {
        DbContextOptions<EngagementDbContext> options = new DbContextOptionsBuilder<EngagementDbContext>()
            .UseSqlServer("Server=unused;Database=fixture;User ID=reader;Password=unused")
            .Options;
        using EngagementDbContext context = new(options);
        Assert.DoesNotContain(typeof(EngagementDbContext).GetProperties(BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance),
            property => property.PropertyType.IsGenericType && property.PropertyType.GetGenericTypeDefinition() == typeof(DbSet<>));
        Assert.False(context.Database.HasPendingModelChanges());
    }

    [Fact]
    public void Direct_save_overloads_are_disabled()
    {
        DbContextOptions<EngagementDbContext> options = new DbContextOptionsBuilder<EngagementDbContext>()
            .UseSqlServer("Server=unused;Database=fixture;User ID=writer;Password=unused").Options;
        using EngagementDbContext context = new(options);
        Assert.IsAssignableFrom<OrderPro.BuildingBlocks.Infrastructure.Data.ModuleDbContext>(context);
        Assert.Throws<InvalidOperationException>(() => context.SaveChanges());
        Assert.Throws<InvalidOperationException>(() => context.SaveChanges(false));
        Assert.Throws<InvalidOperationException>(() => { _ = context.SaveChangesAsync(TestContext.Current.CancellationToken); });
        Assert.Throws<InvalidOperationException>(() => { _ = context.SaveChangesAsync(false, TestContext.Current.CancellationToken); });
    }

    [Fact]
    public async Task Seven_command_ports_resolve_shared_repositories_and_ledger_guard()
    {
        using var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:WriteDatabase"] = "Server=unused;Database=fixture;User ID=writer;Password=unused",
            ["ConnectionStrings:ReadDatabase"] = "Server=unused;Database=fixture;User ID=reader;Password=unused"
        };
        IServiceCollection services = new ServiceCollection().AddLogging().AddEngagementModule(configuration);
        await using ServiceProvider provider = services.BuildServiceProvider();
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        Type[] ports = [.. typeof(Discount).Assembly.GetTypes().Where(type => type.IsInterface &&
            type.GetInterfaces().Any(contract => contract.IsGenericType &&
                contract.GetGenericTypeDefinition() == typeof(IGenericCommandRepository<,>)))];
        Assert.Equal(7, ports.Length);
        foreach (Type port in ports)
        {
            Type generic = Assert.Single(port.GetInterfaces(), contract => contract.IsGenericType &&
                contract.GetGenericTypeDefinition() == typeof(IGenericCommandRepository<,>));
            Type entity = generic.GetGenericArguments()[0];
            Type implementation = scope.ServiceProvider.GetRequiredService(port).GetType();
            Assert.Equal(typeof(GenericCommandRepository<,,>).MakeGenericType(entity, typeof(Guid), typeof(EngagementDbContext)),
                implementation.BaseType);
            Assert.Equal(typeof(CommandRepositoryContext<EngagementDbContext>),
                Assert.Single(Assert.Single(implementation.GetConstructors()).GetParameters()).ParameterType);
        }

        IUnitOfWork owner = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        Assert.Equal(typeof(EfUnitOfWork<EngagementDbContext>), owner.GetType().BaseType);
        Assert.DoesNotContain(typeof(EngagementDbContext).Assembly.GetReferencedAssemblies(), item =>
            item.Name == "OrderPro.Modules.Engagement.Presentation");

        EngagementDbContext context = scope.ServiceProvider.GetRequiredService<EngagementDbContext>();
        DiscountUsage usage = DiscountUsage.RecordDiscount(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1,
            "fixture", null, DateTime.UtcNow).Value;
        context.Entry(usage).State = EntityState.Modified;
        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => owner.SaveChangesAsync(TestContext.Current.CancellationToken));
        Assert.Equal("Discount attribution ledgers are append-only.", error.Message);
    }
}
