using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMutationReceipts;

namespace OrderPro.Modules.Customers.Infrastructure.Database.Commands;

internal static class CustomersCommandRepositoryRegistration
{
    internal static void AddCustomersCommandRepositories(this IServiceCollection services)
    {
        var registrations = new Dictionary<Type, Type>();
        foreach (Type implementation in typeof(CustomersDbContext).Assembly.DefinedTypes.Where(type =>
                     type.IsClass && !type.IsAbstract && !type.ContainsGenericParameters))
        {
            bool isGeneric = implementation.BaseType is { IsGenericType: true } parent
                && parent.GetGenericTypeDefinition() == typeof(GenericCommandRepository<,,>);
            Type[] contracts = [.. implementation.GetInterfaces().Where(IsCommandRepositoryContract)];
            if (contracts.Length == 0 && !isGeneric)
            {
                continue;
            }

            if (!isGeneric)
            {
                throw new InvalidOperationException($"Command repository {implementation} must derive from GenericRepository.");
            }

            Type[] arguments = implementation.BaseType!.GetGenericArguments();
            if (arguments[2] != typeof(CustomersDbContext) || arguments[0].Assembly != typeof(Customer).Assembly)
            {
                throw new InvalidOperationException($"Repository {implementation} must use a Customers entity and DbContext.");
            }

            if (contracts is not [Type contract])
            {
                throw new InvalidOperationException($"Repository {implementation} must implement one Customers command repository contract.");
            }

            if (!registrations.TryAdd(contract, implementation) || services.Any(service => service.ServiceType == contract))
            {
                throw new InvalidOperationException($"Multiple registrations for command repository {contract}.");
            }
        }

        foreach ((Type contract, Type implementation) in registrations)
        {
            services.AddScoped(contract, implementation);
        }

        static bool IsCommandRepositoryContract(Type type) =>
            (type.Assembly == typeof(Customer).Assembly || type.Assembly == Application.AssemblyReference.Assembly)
            && type.Name.EndsWith("Repository", StringComparison.Ordinal)
            && type != typeof(ICustomerMutationReceiptCommandRepository)
            && !typeof(IQueryRepository).IsAssignableFrom(type);
    }
}
