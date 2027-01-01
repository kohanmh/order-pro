using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

namespace OrderPro.BuildingBlocks.Infrastructure.Data;

public static class ModuleCommandPersistenceExtensions
{
    /// <summary>
    /// Registers the owning module's SQL Server write context, UnitOfWork, transaction executor
    /// and command repositories with the shared domain outbox interceptor.
    /// The caller retains its validated WriteDatabase and schema selection.
    /// </summary>
    public static IServiceCollection AddModuleCommandPersistence<TDbContext, TContract, TUnitOfWork>(
        this IServiceCollection services, string writeConnectionString, string schema)
        where TDbContext : ModuleDbContext
        where TContract : class, ICommandUnitOfWork
        where TUnitOfWork : class, TContract
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(writeConnectionString);
        ArgumentException.ThrowIfNullOrWhiteSpace(schema);
        if (services.Any(service => service.ServiceType == typeof(TDbContext)))
        {
            throw new InvalidOperationException("The module DbContext is already registered.");
        }

        services.AddDbContext<TDbContext>((provider, options) =>
        {
            options.UseSqlServer(writeConnectionString,
                sql => sql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, schema));
            options.AddModuleDomainOutbox<TDbContext>(provider);
        });
        services.AddModuleCommandPersistence<TDbContext, TContract, TUnitOfWork>();
        return services.AddModuleCommandRepositories<TDbContext>();
    }

    /// <summary>
    /// Registers command persistence for an opted-in module after its scoped DbContext is registered.
    /// Existing module-specific registrations can migrate independently.
    /// </summary>
    public static IServiceCollection AddModuleCommandPersistence<TDbContext, TContract, TUnitOfWork>(
        this IServiceCollection services)
        where TDbContext : DbContext
        where TContract : class, ICommandUnitOfWork
        where TUnitOfWork : class, TContract
    {
        if (!typeof(EfUnitOfWork<TDbContext>).IsAssignableFrom(typeof(TUnitOfWork)))
        {
            throw new InvalidOperationException("The unit of work must use the module DbContext.");
        }

        if (typeof(TContract) == typeof(ICommandUnitOfWork)
            || services.Any(service => service.ServiceType == typeof(TContract)
                || service.ServiceType == typeof(ITransactionExecutor<TContract>)))
        {
            throw new InvalidOperationException("Command persistence requires a unique module contract.");
        }

        ServiceDescriptor[] contexts = [.. services.Where(service => service.ServiceType == typeof(TDbContext))];
        if (contexts is not [{ Lifetime: ServiceLifetime.Scoped }])
        {
            throw new InvalidOperationException("Register the module DbContext once with scoped lifetime.");
        }

        services.AddScoped(provider => new CommandRepositoryContext<TDbContext>(provider.GetRequiredService<TDbContext>()));
        services.AddScoped<TContract, TUnitOfWork>();
        services.AddScoped<ITransactionExecutor<TContract>, EfTransactionExecutor<TContract, TDbContext>>();
        return services;
    }
}
