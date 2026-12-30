using System.Reflection;
using System.Text.RegularExpressions;
using Mono.Cecil;
using Mono.Cecil.Cil;
using NetArchTest.Rules;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Customers.ArchitectureTests.Abstractions;
using OrderPro.Modules.Customers.Infrastructure;

namespace OrderPro.Modules.Customers.ArchitectureTests.Application;

public sealed class CustomerQueryPersistenceTests : BaseTest
{
    [Fact]
    public void Executor_requires_a_consistency_policy_for_every_query()
    {
        MethodInfo[] methods = typeof(IDapperQueryExecutor<CustomersQueryModule>).GetMethods();
        Assert.NotEmpty(methods);
        Assert.All(methods, method =>
        {
            ParameterInfo policy = method.GetParameters()[0];
            Assert.Equal(typeof(QueryConsistency), policy.ParameterType);
            Assert.False(policy.IsOptional);
        });
    }

    [Fact]
    public void Sensitive_repository_reads_require_primary()
    {
        string[] strongQueryIds =
        [
            "Customers.CanAccessStoreOrderHistory",
            "Customers.CustomerExists",
            "Customers.CustomerExistsForCreditLedger",
            "Customers.FindNearbyStoreCandidates",
            "Customers.GetAccessibleCustomers",
            "Customers.GetActiveCustomerCampaignCategoryIds",
            "Customers.GetActiveStoreVendorIds",
            "Customers.GetAssignedCustomerCategories",
            "Customers.GetAssignedStoreCategories",
            "Customers.GetAssignedVendorIdsForStore",
            "Customers.GetCurrentCustomerAccess",
            "Customers.GetCurrentStores",
            "Customers.GetCustomer",
            "Customers.GetCustomerCampaignUsers",
            "Customers.GetCustomerCreditLedgerPage",
            "Customers.GetDiscountCustomer",
            "Customers.GetDiscountCustomerCategoryIds",
            "Customers.GetDiscountStore",
            "Customers.GetDiscountStoreCategoryIds",
            "Customers.GetDiscountStoreRestrictions",
            "Customers.GetExistingStoreCampaignCategoryIds",
            "Customers.GetLatestVendorBranchAccessRequestStatus",
            "Customers.GetMyStoreBranchLinks",
            "Customers.GetMyStores",
            "Customers.GetOrderableBranchLinks",
            "Customers.GetStoreAccessGrants",
            "Customers.GetStoreCampaignUsers",
            "Customers.GetStoreCoordinates",
            "Customers.GetStoreVendorBranches",
            "Customers.GetStoreVendorBranchIds",
            "Customers.IsMember",
            "Customers.IsVendorAssignedToStore",
            "Customers.PostalCities",
            "Customers.PostalProvinces",
            "Customers.StoreExists",
            "Customers.StoreExistsForCategories",
        ];
        using var module = ModuleDefinition.ReadModule(InfrastructureAssembly.Location);
        ILookup<string, Instruction> queryArguments = module.GetTypes().SelectMany(type => type.Methods)
            .Where(method => method.HasBody)
            .SelectMany(method => method.Body.Instructions)
            .Where(instruction => instruction.OpCode == OpCodes.Ldstr)
            .ToLookup(instruction => (string)instruction.Operand, StringComparer.Ordinal);

        foreach (string queryId in strongQueryIds)
        {
            Assert.True(queryArguments.Contains(queryId), queryId);
            Assert.All(queryArguments[queryId], argument =>
                Assert.True(argument.Previous?.OpCode == OpCodes.Ldc_I4_2, queryId));
        }
    }

    [Fact]
    public void Query_handlers_have_no_direct_database_dependencies()
    {
        TypeInfo[] handlers = [.. ApplicationAssembly.DefinedTypes.Where(type => !type.IsAbstract
            && type.ImplementedInterfaces.Any(contract => contract.IsGenericType
                && contract.GetGenericTypeDefinition() == typeof(IQueryHandler<,>)))];
        Assert.True(handlers.Length >= 53);
        string names = string.Join("|", handlers.Select(type => Regex.Escape(type.Name)));
        Types.InAssembly(ApplicationAssembly).That().HaveNameMatching($"^({names})$")
            .Should().NotHaveDependencyOnAny("Dapper", "System.Data.Common", "Microsoft.Data.SqlClient",
                "Microsoft.EntityFrameworkCore", typeof(IDbConnectionFactory).FullName!, "OrderPro.BuildingBlocks.Application.Data.ITransactionExecutor",
                "OrderPro.BuildingBlocks.Domain.IGenericCommandRepository",
                "OrderPro.Modules.Customers.Application.Customers.Commands.Persistence", "OrderPro.Modules.Customers.Application.Abstractions.Data")
            .GetResult().ShouldBeSuccessful();
    }

    [Fact]
    public void Application_has_no_persistence_implementation_dependencies()
    {
        Types.InAssembly(ApplicationAssembly).Should()
            .NotHaveDependencyOnAny("Dapper", "System.Data.Common", "Microsoft.Data.SqlClient",
                "Microsoft.EntityFrameworkCore", "OrderPro.Modules.Customers.Infrastructure",
                "OrderPro.BuildingBlocks.Infrastructure", typeof(IDbConnectionFactory).FullName!)
            .GetResult().ShouldBeSuccessful();
    }

    [Fact]
    public void Only_approved_query_adapters_can_call_the_shared_executor()
    {
        using var module = ModuleDefinition.ReadModule(InfrastructureAssembly.Location);
        var allowed = InfrastructureAssembly.DefinedTypes
            .Where(type => typeof(IQueryRepository).IsAssignableFrom(type) && !type.IsAbstract)
            .Select(type => type.FullName!)
            .Append("OrderPro.Modules.Customers.Infrastructure.Stores.StorePostalGeographyReader")
            .ToHashSet(StringComparer.Ordinal);

        foreach (TypeDefinition type in module.GetTypes())
        {
            foreach (MethodReference call in type.Methods.Where(method => method.HasBody)
                .SelectMany(method => method.Body.Instructions)
                .Select(instruction => instruction.Operand)
                .OfType<MethodReference>()
                .Where(call => call.DeclaringType.GetElementType().FullName == typeof(IDapperQueryExecutor<>).FullName))
            {
                TypeDefinition owner = type;
                while (owner.DeclaringType is TypeDefinition outer)
                {
                    owner = outer;
                }

                Assert.True(allowed.Contains(owner.FullName), $"{owner.FullName} calls {call.FullName}");
                GenericInstanceType executor = Assert.IsType<GenericInstanceType>(call.DeclaringType);
                Assert.Equal(typeof(CustomersQueryModule).FullName, Assert.Single(executor.GenericArguments).FullName);
            }
        }
    }

    [Fact]
    public void Query_repositories_use_the_module_executor()
    {
        TypeInfo[] repositories = [.. InfrastructureAssembly.DefinedTypes.Where(type => type.IsClass && !type.IsAbstract
            && (type.Name.EndsWith("QueryRepository", StringComparison.Ordinal)
                || typeof(IQueryRepository).IsAssignableFrom(type)))];

        Assert.NotEmpty(repositories);
        foreach (TypeInfo repository in repositories)
        {
            Assert.EndsWith("QueryRepository", repository.Name, StringComparison.Ordinal);
            Assert.True(typeof(IQueryRepository).IsAssignableFrom(repository), repository.FullName);
            ConstructorInfo constructor = Assert.Single(repository.DeclaredConstructors);
            Assert.Contains(constructor.GetParameters(),
                parameter => parameter.ParameterType == typeof(IDapperQueryExecutor<CustomersQueryModule>));
        }

        string names = string.Join("|", repositories.Select(type => Regex.Escape(type.Name)));
        Types.InAssembly(InfrastructureAssembly).That().HaveNameMatching($"^({names})$")
            .Should().NotHaveDependencyOnAny("Dapper", "System.Data.Common", "Microsoft.Data.SqlClient",
                typeof(IDbConnectionFactory).FullName!)
            .GetResult().ShouldBeSuccessful();
    }
}
