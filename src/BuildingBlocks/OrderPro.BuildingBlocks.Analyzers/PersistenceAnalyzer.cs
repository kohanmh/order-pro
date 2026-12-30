using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace OrderPro.BuildingBlocks.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PersistenceAnalyzer : DiagnosticAnalyzer
{
    private const string DbContext = "Microsoft.EntityFrameworkCore.DbContext";
    private const string EfContextDependencies = "Microsoft.EntityFrameworkCore.Internal.IDbContextDependencies";
    private const string EfStateManager = "Microsoft.EntityFrameworkCore.ChangeTracking.Internal.IStateManager";
    private const string DbConnection = "System.Data.Common.DbConnection";
    private const string DbSet = "Microsoft.EntityFrameworkCore.DbSet<TEntity>";
    private const string ConnectionFactory = "OrderPro.BuildingBlocks.Application.Data.IDbConnectionFactory";
    private const string QueryExecutor = "OrderPro.BuildingBlocks.Infrastructure.Data.Queries.IDapperQueryExecutor<TModule>";
    private const string ReadTransactionExecutor = "OrderPro.BuildingBlocks.Application.Data.IReadTransactionExecutor<TModule>";
    private const string WriteTransactionExecutor = "OrderPro.BuildingBlocks.Application.Data.ITransactionExecutor<TUnitOfWork>";
    private const string QueryPolicy = "OrderPro.BuildingBlocks.Application.Data.QueryConsistency";
    private const string IdempotencyStore = "OrderPro.BuildingBlocks.Application.Idempotency.IBusinessIdempotencyStore";
    private const string IdempotencyExecutor = "OrderPro.BuildingBlocks.Application.Idempotency.IBusinessIdempotency<TModule>";
    private const string IdempotencyPolicy = "OrderPro.BuildingBlocks.Application.Idempotency.IIdempotencyPolicy<TModule>";
    private const string ConfigurationNamespace = "Microsoft.Extensions.Configuration";
    private static readonly DiagnosticDescriptor Save = Rule("OPP001", "Direct EF save", "Save changes through the module UnitOfWork");
    private static readonly DiagnosticDescriptor Context = Rule("OPP002", "Unauthorized context", "EF context access is confined to approved persistence owners");
    private static readonly DiagnosticDescriptor Dapper = Rule("OPP003", "Direct Dapper access", "Execute query SQL through the module query executor");
    private static readonly DiagnosticDescriptor Connection = Rule("OPP004", "Unauthorized connection", "Use the owning persistence infrastructure for database connections");
    private static readonly DiagnosticDescriptor WriteQuery = Rule("OPP005", "Write credentials in query path", "Query paths must use dedicated read-only credentials");
    private static readonly DiagnosticDescriptor EfWrite = Rule("OPP006", "Direct EF write", "EF bulk writes and raw SQL are forbidden in module use cases and repositories");
    private static readonly DiagnosticDescriptor Transaction = Rule("OPP007", "Unauthorized transaction", "Use the approved transaction owner");
    private static readonly DiagnosticDescriptor Leakage = Rule("OPP008", "Persistence abstraction leaks", "Do not expose provider types or IQueryable through module application contracts");
    private static readonly DiagnosticDescriptor Consistency = Rule("OPP009", "Query consistency policy required", "Pass QueryConsistency.Eventual or QueryConsistency.Strong explicitly to the module query executor");
    private static readonly DiagnosticDescriptor Idempotency = Rule("OPP010", "Module idempotency boundary required", "Use IBusinessIdempotencyStore<TModule> with the owning module's Application marker");
    private static readonly DiagnosticDescriptor ModuleBoundary = Rule("OPP011", "Cross-module implementation dependency", "Use the owning module's PublicApi or IntegrationEvents contract instead of its implementation");
    private static readonly DiagnosticDescriptor LegacyMessaging = Rule("OPP012", "Legacy messaging setup", "Use the shared Unified messaging registration and model mapping");

    private static readonly DiagnosticDescriptor IdempotentMutation = Rule("OPP013", "Idempotency executor required", "Use the shared module idempotency executor; do not reserve, complete or construct persistence requests directly");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        [Save, Context, Dapper, Connection, WriteQuery, EfWrite, Transaction, Leakage,
            Consistency, Idempotency, ModuleBoundary, LegacyMessaging, IdempotentMutation];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            var ownership = new PersistenceOwnership(start.Options.AnalyzerConfigOptionsProvider.GlobalOptions);
            start.RegisterOperationAction(operation => AnalyzeOperation(operation, ownership), OperationKind.Invocation, OperationKind.MethodReference,
                OperationKind.ObjectCreation, OperationKind.PropertyReference, OperationKind.Conversion, OperationKind.VariableDeclarator,
                OperationKind.TypeOf, OperationKind.With);
            start.RegisterSymbolAction(symbol => AnalyzeSignature(symbol, ownership),
                SymbolKind.Field, SymbolKind.Property, SymbolKind.Method, SymbolKind.Event);
            if (ownership.IsEnabled)
            {
                start.RegisterSymbolAction(symbol => AnalyzeType(symbol, ownership), SymbolKind.NamedType);
            }
        });
    }

    private static void AnalyzeOperation(OperationAnalysisContext context, PersistenceOwnership ownership)
    {
        IOperation operation = context.Operation;
        string? owner = context.ContainingSymbol.ContainingType?.ToDisplayString();
        bool composition = ownership.IsConfigurationOwner(owner);
        IMethodSymbol? called = operation switch
        {
            IInvocationOperation call => call.TargetMethod,
            IMethodReferenceOperation method => method.Method,
            _ => null
        };
        if (called is not null)
        {
            IMethodSymbol method = called.ReducedFrom ?? called;
            string ns = method.ContainingNamespace.ToDisplayString();
            string name = method.Name;
            if (ownership.IsEnabled && ownership.IsForeignImplementation(method.ContainingType))
            {
                Report(context, ModuleBoundary);
            }
            else if (ownership.IsEnabled && Inherits(method.ContainingType, QueryExecutor)
                && !HasExplicitQueryPolicy(operation))
            {
                Report(context, Consistency);
            }
            else if (ownership.IsEnabled && IsLegacyMessagingSetup(method))
            {
                Report(context, LegacyMessaging);
            }
            else if ((Inherits(method.ContainingType, DbContext)
                || (ownership.IsEnabled && IsEfContextService(method.ContainingType, EfStateManager)))
                && name is "SaveChanges" or "SaveChangesAsync")
            {
                Report(context, Save);
            }
            else if (ns == "Dapper" && !IsParameterConstruction(method))
            {
                Report(context, Dapper);
            }
            else if (ns.StartsWith("Microsoft.EntityFrameworkCore", System.StringComparison.Ordinal)
                && name is "ExecuteUpdate" or "ExecuteUpdateAsync" or "ExecuteDelete" or "ExecuteDeleteAsync"
                    or "ExecuteSql" or "ExecuteSqlAsync" or "ExecuteSqlRaw" or "ExecuteSqlRawAsync"
                    or "ExecuteSqlInterpolated" or "ExecuteSqlInterpolatedAsync" or "SqlQuery" or "SqlQueryRaw"
                    or "FromSql" or "FromSqlRaw" or "FromSqlInterpolated")
            {
                Report(context, EfWrite);
            }
            else if ((ns.StartsWith("Microsoft.EntityFrameworkCore", System.StringComparison.Ordinal)
                    || ns is "System.Data" or "System.Data.Common" or "Microsoft.Data.SqlClient" or "System.Data.SqlClient")
                && name is "BeginTransaction" or "BeginTransactionAsync" or "UseTransaction" or "UseTransactionAsync"
                    or "Commit" or "CommitAsync" or "Rollback" or "RollbackAsync"
                    or "CommitTransaction" or "CommitTransactionAsync" or "RollbackTransaction" or "RollbackTransactionAsync")
            {
                Report(context, Transaction);
            }
            else if (IsConnectionConfiguration(method, operation) && !composition)
            {
                Report(context, WriteQuery);
            }
            else if (ns.StartsWith("Microsoft.Extensions.DependencyInjection", System.StringComparison.Ordinal)
                && name.StartsWith("Get", System.StringComparison.Ordinal) && !composition
                && method.TypeArguments.Any(IsConnectionFactory))
            {
                Report(context, Connection);
            }
        }

        if (operation is IObjectCreationOperation && operation.Type?.ToDisplayString() == "System.Transactions.TransactionScope")
        {
            Report(context, Transaction);
        }
        else if (operation is IPropertyReferenceOperation property
            && property.Property.ContainingNamespace.ToDisplayString() == ConfigurationNamespace
            && !composition && property.Arguments.Any(argument => IsConnectionKeyOrDynamic(argument.Value.ConstantValue)))
        {
            Report(context, WriteQuery);
        }

        ITypeSymbol? type = operation switch
        {
            IVariableDeclaratorOperation variable => variable.Symbol.Type,
            ITypeOfOperation typeOf => typeOf.TypeOperand,
            _ => operation.Type
        };
        if (ownership.RequiresIdempotencyExecutor(owner) && (HasRawIdempotencyStore(type)
            || HasRawIdempotencyStore(called?.ContainingType) || called?.TypeArguments.Any(HasRawIdempotencyStore) == true
            || ((operation is IObjectCreationOperation or IWithOperation) && type?.ToDisplayString() == "OrderPro.BuildingBlocks.Application.Idempotency.BusinessIdempotencyRequest")
            || (called is not null && IsFingerprintHash(called.ContainingType))))
        {
            Report(context, IdempotentMutation);
        }
        else if (ownership.IsEnabled && (ownership.HasInvalidIdempotencyStore(type)
            || called?.TypeArguments.Any(ownership.HasInvalidIdempotencyStore) == true))
        {
            Report(context, Idempotency);
        }
        else if (ownership.IsEnabled && (ownership.IsForeignImplementation(type)
            || called?.TypeArguments.Any(ownership.IsForeignImplementation) == true))
        {
            Report(context, ModuleBoundary);
        }
        else if (ownership.HasInvalidQueryExecutor(type) || called?.TypeArguments.Any(ownership.HasInvalidQueryExecutor) == true)
        {
            Report(context, Dapper);
        }
        else if (ownership.IsEnabled && IsDirectMessagingType(type))
        {
            Report(context, LegacyMessaging);
        }
        else if (IsConnectionType(type) || (IsConnectionFactory(type) && !composition))
        {
            Report(context, Connection);
        }
        else if (IsContextType(type, ownership) && !ownership.OwnsContext(owner))
        {
            Report(context, Context);
        }
    }

    private static bool HasExplicitQueryPolicy(IOperation operation) =>
        operation is IInvocationOperation invocation && invocation.Arguments.Any(argument =>
            !argument.IsImplicit
            && argument.Parameter?.Type.ToDisplayString() == QueryPolicy
            && argument.Value is IFieldReferenceOperation field
            && field.Field.ContainingType.ToDisplayString() == QueryPolicy
            && field.Field.Name is "Strong" or "Eventual");

    // Parameter binding is safe without access to a command, connection, or reader.
    private static bool IsParameterConstruction(IMethodSymbol method) =>
        method.ContainingType.ToDisplayString() == "Dapper.DynamicParameters"
        && method.Name is "Add" or "AddDynamicParams";

    private static bool IsDirectMessagingType(ITypeSymbol? type) =>
        Contains(type, "OrderPro.BuildingBlocks.Application.EventBus.IEventBus")
        || Contains(type, "MassTransit.IBus")
        || Contains(type, "MassTransit.IPublishEndpoint")
        || Contains(type, "MassTransit.ISendEndpointProvider")
        || Contains(type, "MassTransit.ISendEndpoint")
        || Contains(type, "OrderPro.BuildingBlocks.Infrastructure.Inbox.InboxMessage")
        || Contains(type, "OrderPro.BuildingBlocks.Infrastructure.Outbox.OutboxMessage")
        || Contains(type, "OrderPro.BuildingBlocks.Infrastructure.Inbox.InboxMessageConsumer")
        || Contains(type, "OrderPro.BuildingBlocks.Infrastructure.Outbox.OutboxMessageConsumer");

    private static bool IsLegacyMessagingSetup(IMethodSymbol method) =>
        IsDirectMessagingType(method.ContainingType)
        || method.ContainingType.ToDisplayString() is
            "OrderPro.BuildingBlocks.Infrastructure.Messaging.Inbox.ModuleInboxRegistration"
            or "OrderPro.BuildingBlocks.Infrastructure.Messaging.Outbox.ModuleOutboxRegistration"
        || (method.ContainingNamespace.ToDisplayString().StartsWith("MassTransit", System.StringComparison.Ordinal)
            && method.Name is "AddEntityFrameworkOutbox" or "UseEntityFrameworkOutbox" or "Publish" or "Send" or "GetSendEndpoint");

    private static void AnalyzeType(SymbolAnalysisContext context, PersistenceOwnership ownership)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (ownership.RequiresIdempotencyExecutor(type.ToDisplayString()) && (HasRawIdempotencyStore(type.BaseType)
            || type.Interfaces.Any(contract => HasRawIdempotencyStore(contract) || Inherits(contract, IdempotencyExecutor))))
        {
            context.ReportDiagnostic(Diagnostic.Create(IdempotentMutation, type.Locations.FirstOrDefault()));
        }
        else if (type.Interfaces.Any(contract => Inherits(contract, QueryExecutor)))
        {
            context.ReportDiagnostic(Diagnostic.Create(Dapper, type.Locations.FirstOrDefault()));
        }
        else if (type.Interfaces.Any(contract =>
            Inherits(contract, ReadTransactionExecutor) || Inherits(contract, WriteTransactionExecutor)))
        {
            context.ReportDiagnostic(Diagnostic.Create(Transaction, type.Locations.FirstOrDefault()));
        }
        else if (type.Interfaces.Any(ownership.HasInvalidIdempotencyStore))
        {
            context.ReportDiagnostic(Diagnostic.Create(Idempotency, type.Locations.FirstOrDefault()));
        }
        else if (ownership.IsForeignImplementation(type.BaseType) || type.Interfaces.Any(ownership.IsForeignImplementation))
        {
            context.ReportDiagnostic(Diagnostic.Create(ModuleBoundary, type.Locations.FirstOrDefault()));
        }
    }

    private static void AnalyzeSignature(SymbolAnalysisContext context, PersistenceOwnership ownership)
    {
        ISymbol symbol = context.Symbol;
        if (symbol.IsImplicitlyDeclared || symbol.ContainingType is null)
        {
            return;
        }

        string owner = symbol.ContainingType.ToDisplayString();
        ITypeSymbol[] types = symbol switch
        {
            IMethodSymbol method => [method.ReturnType, .. method.Parameters.Select(p => p.Type)],
            IPropertySymbol property => [property.Type],
            IFieldSymbol field => [field.Type],
            IEventSymbol eventSymbol => [eventSymbol.Type],
            _ => []
        };
        foreach (ITypeSymbol type in types)
        {
            DiagnosticDescriptor? rule = SignatureRule(type, owner, ownership);
            if (rule is not null)
            {
                context.ReportDiagnostic(Diagnostic.Create(rule, symbol.Locations.FirstOrDefault()));
                return;
            }
        }
    }

    private static DiagnosticDescriptor? SignatureRule(ITypeSymbol type, string owner, PersistenceOwnership ownership)
    {
        if (ownership.RequiresIdempotencyExecutor(owner) && HasRawIdempotencyStore(type))
        {
            return IdempotentMutation;
        }

        if (ownership.IsEnabled && ownership.HasInvalidIdempotencyStore(type))
        {
            return Idempotency;
        }

        if (ownership.IsEnabled && ownership.IsForeignImplementation(type))
        {
            return ModuleBoundary;
        }

        if (ownership.HasInvalidQueryExecutor(type))
        {
            return Dapper;
        }

        if (ownership.IsEnabled && IsDirectMessagingType(type))
        {
            return LegacyMessaging;
        }

        if (IsContextType(type, ownership) && !ownership.OwnsContext(owner))
        {
            return Context;
        }

        if (IsConnectionType(type) || (IsConnectionFactory(type) && !ownership.IsConfigurationOwner(owner)))
        {
            return Connection;
        }

        bool applicationSurface = !ownership.IsInfrastructure(owner);
        return applicationSurface && (Contains(type, DbSet)
            || Contains(type, "System.Linq.IQueryable<T>") || Contains(type, "System.Linq.IQueryable")
            || Contains(type, ReadTransactionExecutor)
            || Contains(type, QueryExecutor))
            ? Leakage : null;
    }

    private static bool IsConnectionConfiguration(IMethodSymbol method, IOperation operation)
    {
        string ns = method.ContainingNamespace.ToDisplayString();
        if (method.ContainingType.ToDisplayString() == "OrderPro.BuildingBlocks.Infrastructure.Data.DbConnectionFactory"
            && method.Name is "GetRequiredConnectionString" or "GetRequiredIsolatedConnectionStrings")
        {
            return true;
        }

        if (ns == ConfigurationNamespace)
        {
            return method.Name == "GetConnectionString"
                || (method.Name is "GetSection" or "GetRequiredSection" or "GetValue"
                    && (operation is not IInvocationOperation call || call.Arguments
                        .Where(a => a.Parameter?.Name == "key").Any(a => IsConnectionKeyOrDynamic(a.Value.ConstantValue))));
        }

        return method.ContainingType.ToDisplayString() == "System.Environment"
            && method.Name is "GetEnvironmentVariable" or "GetEnvironmentVariables"
            && (operation is not IInvocationOperation environment || environment.Arguments.Length == 0
                || IsConnectionKeyOrDynamic(environment.Arguments[0].Value.ConstantValue));
    }

    private static bool IsConnectionKeyOrDynamic(Optional<object?> constant) =>
        !constant.HasValue || (constant.Value is string key
            && key.StartsWith("ConnectionStrings", System.StringComparison.OrdinalIgnoreCase));

    private static bool IsContextType(ITypeSymbol? type, PersistenceOwnership ownership) =>
        Contains(type, DbContext) || Contains(type, DbSet)
        || (ownership.IsEnabled && (IsEfContextService(type, EfContextDependencies)
            || IsEfContextService(type, EfStateManager)));

    private static bool IsEfContextService(ITypeSymbol? type, string contract) =>
        Contains(type, contract)
        || (type is INamedTypeSymbol named && named.AllInterfaces.Any(item => Inherits(item, contract)));

    private static bool IsConnectionType(ITypeSymbol? type) => Contains(type, DbConnection)
        || Contains(type, "System.Data.Common.DbCommand") || Contains(type, "System.Data.IDbConnection")
        || Contains(type, "System.Data.IDbCommand") || Contains(type, "System.Data.Common.DbTransaction")
        || Contains(type, "System.Data.IDbTransaction");

    private static bool IsConnectionFactory(ITypeSymbol? type) => Contains(type, ConnectionFactory)
        || type is INamedTypeSymbol named && named.AllInterfaces.Any(contract => Inherits(contract, ConnectionFactory));

    private static bool IsFingerprintHash(ITypeSymbol? type) =>
        Inherits(type, "System.Security.Cryptography.HashAlgorithm")
        || Inherits(type, "System.Security.Cryptography.IncrementalHash");

    private static bool HasRawIdempotencyStore(ITypeSymbol? type) => type switch
    {
        IArrayTypeSymbol array => HasRawIdempotencyStore(array.ElementType),
        INamedTypeSymbol named => named.OriginalDefinition.ToDisplayString() is IdempotencyStore + "<TModule>"
                or "OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified.ModuleIdempotencyStore<TDbContext>"
            || named.TypeArguments.Any(HasRawIdempotencyStore)
            || named.AllInterfaces.Any(contract => contract.OriginalDefinition.ToDisplayString() == IdempotencyStore + "<TModule>"),
        _ => false
    };

    private static bool Contains(ITypeSymbol? type, string name) => Inherits(type, name)
        || type is INamedTypeSymbol generic && generic.OriginalDefinition.ToDisplayString()
            is not ("OrderPro.BuildingBlocks.Infrastructure.Data.CommandRepositoryContext<TDbContext>"
                or "OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified.ModuleIdempotencyStore<TDbContext>")
            && generic.TypeArguments.Any(argument => Contains(argument, name))
        || type is IArrayTypeSymbol array && Contains(array.ElementType, name);

    private static bool Inherits(ITypeSymbol? type, string name)
    {
        for (var current = type as INamedTypeSymbol; current is not null; current = current.BaseType)
        {
            if (current.OriginalDefinition.ToDisplayString() == name)
            {
                return true;
            }
        }

        return false;
    }

    private static void Report(OperationAnalysisContext context, DiagnosticDescriptor descriptor) =>
        context.ReportDiagnostic(Diagnostic.Create(descriptor, context.Operation.Syntax.GetLocation()));

    private static DiagnosticDescriptor Rule(string id, string title, string message) =>
        new(id, title, message, "Persistence", DiagnosticSeverity.Error, isEnabledByDefault: true);

    private sealed class PersistenceOwnership(AnalyzerConfigOptions options)
    {
        private readonly string module = Get(options, "module");
        private readonly string configuration = Get(options, "configuration_owner");
        private readonly string queryModule = Get(options, "query_module");
        private readonly ImmutableHashSet<string> contexts = Get(options, "context_owners").Split('|')
            .Select(name => name.Trim()).Where(name => name.Length != 0)
            .ToImmutableHashSet(System.StringComparer.Ordinal);

        internal bool IsConfigurationOwner(string? owner) => owner == configuration;
        internal bool IsEnabled => module.Length != 0;
        private readonly bool executorRequired = Get(options, "idempotency_executor") == "true";
        internal bool RequiresIdempotencyExecutor(string? owner) => executorRequired && IsEnabled
            && owner?.StartsWith(module + ".Application.", System.StringComparison.Ordinal) == true;
        internal bool OwnsContext(string? owner) => owner is not null && contexts.Contains(owner);
        internal bool IsInfrastructure(string owner) =>
            module.Length != 0 && owner.StartsWith(module + ".Infrastructure.", System.StringComparison.Ordinal);

        internal bool HasInvalidQueryExecutor(ITypeSymbol? type) =>
            queryModule.Length != 0 && type switch
            {
                IArrayTypeSymbol array => HasInvalidQueryExecutor(array.ElementType),
                INamedTypeSymbol named when named.OriginalDefinition.ToDisplayString() is QueryExecutor or ReadTransactionExecutor =>
                    named.TypeArguments[0].ToDisplayString() != queryModule
                    || named.TypeArguments[0].ContainingAssembly?.Name != module + ".Infrastructure",
                INamedTypeSymbol named => named.TypeArguments.Any(HasInvalidQueryExecutor),
                _ => false
            };

        internal bool HasInvalidIdempotencyStore(ITypeSymbol? type) => type switch
        {
            IArrayTypeSymbol array => HasInvalidIdempotencyStore(array.ElementType),
            INamedTypeSymbol named => named.OriginalDefinition.ToDisplayString() switch
            {
                IdempotencyStore => true,
                IdempotencyStore + "<TModule>" or IdempotencyExecutor or IdempotencyPolicy => named.TypeArguments[0].ContainingAssembly?.Name != module + ".Application",
                _ => named.TypeArguments.Any(HasInvalidIdempotencyStore)
            },
            _ => false
        };

        internal bool IsForeignImplementation(ITypeSymbol? type)
        {
            if (type is IArrayTypeSymbol array)
            {
                return IsForeignImplementation(array.ElementType);
            }

            if (type is not INamedTypeSymbol named)
            {
                return false;
            }

            string? assembly = named.ContainingAssembly?.Name;
            return (assembly is not null
                && assembly.StartsWith("OrderPro.Modules.", System.StringComparison.Ordinal)
                && !assembly.StartsWith(module + ".", System.StringComparison.Ordinal)
                && !assembly.EndsWith(".PublicApi", System.StringComparison.Ordinal)
                && !assembly.EndsWith(".IntegrationEvents", System.StringComparison.Ordinal))
                || named.TypeArguments.Any(IsForeignImplementation);
        }

        private static string Get(AnalyzerConfigOptions config, string key) =>
            config.TryGetValue("orderpro_persistence_" + key, out string? value) ? value.Trim() : "";
    }
}
