using System.Reflection;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Api.Extensions;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Infrastructure.Composition;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.Modules.DataImport.Bootstrapper;

namespace OrderPro.ArchitectureTests.Layers;

public sealed class ModuleApplicationDiscoveryTests
{
    // Independent acceptance inventory, not registration input.
    private static readonly string[] PresentationOwners =
    [
        "Assistant", "Catalog", "Customers", "Engagement", "FieldSales", "Finance", "Identity",
        "Inventory", "MarketingIntel", "Notification", "Ordering", "Pricing", "SalesAi"
    ];

    [Fact]
    public void Host_composition_registers_all_owned_handlers_validators_and_endpoints_once_with_original_lifetimes()
    {
        using var configuration = new ConfigurationManager();
        configuration["ConnectionStrings:ReadDatabase"] = "Server=unused;Database=test;User ID=fixture_read;Password=unused";
        configuration["ConnectionStrings:WriteDatabase"] = "Server=(local);Database=test;Integrated Security=true";
        IModuleBootstrapper[] modules = ModuleRegistrationExtensions.DiscoverModules();
        IServiceCollection services = new ServiceCollection().AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddApplication([.. modules.Select(module => module.ApplicationAssembly)]);
        services.AddOrderProModules(modules, module => configuration.ForModule(module.Name));

        Assembly[] expectedApplications = [.. PresentationOwners.Append("DataImport")
            .Select(owner => Assembly.Load($"OrderPro.Modules.{owner}.Application"))];
        Assert.Equal(expectedApplications.OrderBy(assembly => assembly.FullName, StringComparer.Ordinal),
            modules.Select(module => module.ApplicationAssembly).OrderBy(assembly => assembly.FullName, StringComparer.Ordinal));

        Assembly[] expectedPresentations = [.. PresentationOwners.Select(owner => Assembly.Load($"OrderPro.Modules.{owner}.Presentation"))];
        Type[] endpointTypes = [.. expectedPresentations.SelectMany(ConcreteTypes).Where(type => type.IsAssignableTo(typeof(IEndpoint)))];
        ServiceDescriptor[] endpointDescriptors = [.. services.Where(descriptor => descriptor.ServiceType == typeof(IEndpoint))];
        Assert.NotEmpty(endpointTypes);
        Assert.Equal(endpointTypes.OrderBy(type => type.FullName, StringComparer.Ordinal),
            endpointDescriptors.Select(descriptor => descriptor.ImplementationType).OrderBy(type => type!.FullName, StringComparer.Ordinal));
        Assert.All(endpointDescriptors, descriptor => Assert.Equal(ServiceLifetime.Transient, descriptor.Lifetime));

        Type[] applicationTypes = [.. expectedApplications.SelectMany(ConcreteTypes)];
        (Type Contract, Type Implementation)[] handlerContracts = applicationTypes.SelectMany(type => type.GetInterfaces()
                .Where(contract => contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IRequestHandler<,>))
                .Select(contract => (Contract: contract, Implementation: type)))
            .ToArray();
        Assert.NotEmpty(handlerContracts);
        foreach ((Type contract, Type implementation) in handlerContracts)
        {
            Assert.Contains(implementation.GetInterfaces(), candidate => candidate.IsGenericType &&
                (candidate.GetGenericTypeDefinition() == typeof(ICommandHandler<>) ||
                 candidate.GetGenericTypeDefinition() == typeof(ICommandHandler<,>) ||
                 candidate.GetGenericTypeDefinition() == typeof(IQueryHandler<,>)));
            ServiceDescriptor descriptor = Assert.Single(services, item => item.ServiceType == contract);
            Assert.Equal(implementation, descriptor.ImplementationType);
            Assert.Equal(ServiceLifetime.Transient, descriptor.Lifetime);
        }

        (Type Contract, Type Implementation)[] validatorContracts = applicationTypes.SelectMany(type => type.GetInterfaces()
                .Where(contract => contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IValidator<>))
                .Select(contract => (Contract: contract, Implementation: type)))
            .ToArray();
        Assert.NotEmpty(validatorContracts);
        foreach ((Type contract, Type implementation) in validatorContracts)
        {
            ServiceDescriptor descriptor = Assert.Single(services, item => item.ServiceType == contract && item.ImplementationType == implementation);
            Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
            Assert.Equal(ServiceLifetime.Scoped, Assert.Single(services, item => item.ServiceType == implementation).Lifetime);
        }

        Assert.Equal(handlerContracts.Length, services.Count(item => item.ServiceType.IsGenericType
            && item.ServiceType.GetGenericTypeDefinition() == typeof(IRequestHandler<,>)));
        Assert.Equal(validatorContracts.Length, services.Count(item => item.ServiceType.IsGenericType
            && item.ServiceType.GetGenericTypeDefinition() == typeof(IValidator<>)));
        Assert.DoesNotContain(expectedApplications.Concat(expectedPresentations).SelectMany(assembly => assembly.GetTypes()),
            type => type.Name == "AssemblyReference");
    }

    [Fact]
    public void Discovery_rejects_unowned_types_and_does_not_invent_a_presentation_for_headless_data_import()
    {
        Assert.Throws<InvalidOperationException>(() => ModuleAssemblyDiscovery.ApplicationOf(typeof(IEndpoint)));
        Assert.Throws<InvalidOperationException>(() => ModuleAssemblyDiscovery.PresentationOf<DataImportBootstrapper>());
    }

    private static IEnumerable<Type> ConcreteTypes(Assembly assembly) =>
        assembly.GetTypes().Where(type => type.IsClass && !type.IsAbstract && !type.ContainsGenericParameters);
}
