using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace OrderPro.BuildingBlocks.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PersistenceAnalyzer : DiagnosticAnalyzer
{
    private const string DbContext = "Microsoft.EntityFrameworkCore.DbContext";
    private const string DbConnection = "System.Data.Common.DbConnection";
    private const string DbSet = "Microsoft.EntityFrameworkCore.DbSet<TEntity>";
    private const string ConnectionFactory = "OrderPro.BuildingBlocks.Application.Data.IDbConnectionFactory";
    private const string ConfigurationNamespace = "Microsoft.Extensions.Configuration";
    private static readonly DiagnosticDescriptor Save = Rule("OPP001", "Direct EF save", "Save changes through the module UnitOfWork");
    private static readonly DiagnosticDescriptor Context = Rule("OPP002", "Unauthorized context", "EF context access is confined to approved persistence owners");
    private static readonly DiagnosticDescriptor Dapper = Rule("OPP003", "Direct Dapper access", "Execute query SQL through the module query executor");
    private static readonly DiagnosticDescriptor Connection = Rule("OPP004", "Unauthorized connection", "Use the owning persistence infrastructure for database connections");
    private static readonly DiagnosticDescriptor WriteQuery = Rule("OPP005", "Write credentials in query path", "Query paths must use dedicated read-only credentials");
    private static readonly DiagnosticDescriptor EfWrite = Rule("OPP006", "Direct EF write", "EF bulk writes and raw SQL are forbidden in module use cases and repositories");
    private static readonly DiagnosticDescriptor Transaction = Rule("OPP007", "Unauthorized transaction", "Use the approved transaction owner");
    private static readonly DiagnosticDescriptor Leakage = Rule("OPP008", "Persistence abstraction leaks", "Do not expose provider types or IQueryable through module application contracts");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        [Save, Context, Dapper, Connection, WriteQuery, EfWrite, Transaction, Leakage];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            var ownership = new PersistenceOwnership(start.Options.AnalyzerConfigOptionsProvider.GlobalOptions);
            start.RegisterOperationAction(operation => AnalyzeOperation(operation, ownership), OperationKind.Invocation, OperationKind.MethodReference,
                OperationKind.ObjectCreation, OperationKind.PropertyReference, OperationKind.Conversion, OperationKind.VariableDeclarator,
                OperationKind.TypeOf);
            start.RegisterSymbolAction(symbol => AnalyzeSignature(symbol, ownership),
                SymbolKind.Field, SymbolKind.Property, SymbolKind.Method, SymbolKind.Event);
        });
    }

    private static void AnalyzeOperation(OperationAnalysisContext context, PersistenceOwnership ownership)
    {
        IOperation operation = context.Operation;
        string? owner = context.ContainingSymbol.ContainingType?.ToDisplayString();
        bool checkout = ownership.IsCheckout(owner);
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
            if (Inherits(method.ContainingType, DbContext) && name is "SaveChanges" or "SaveChangesAsync")
            {
                Report(context, Save);
            }
            else if (ns == "Dapper" && !(checkout && name == "ExecuteScalarAsync"))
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
                    or "Commit" or "CommitAsync" or "Rollback" or "RollbackAsync" && !checkout)
            {
                Report(context, Transaction);
            }
            else if (IsConnectionConfiguration(method, operation) && !composition)
            {
                Report(context, WriteQuery);
            }
            else if (ns.StartsWith("Microsoft.Extensions.DependencyInjection", System.StringComparison.Ordinal)
                && name.StartsWith("Get", System.StringComparison.Ordinal) && !composition
                && method.TypeArguments.Any(arg => Contains(arg, ConnectionFactory)))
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
        if ((IsConnectionType(type) && !checkout)
            || (Contains(type, ConnectionFactory) && !composition && (!checkout || operation is ITypeOfOperation)))
        {
            Report(context, Connection);
        }
        else if ((Contains(type, DbContext) || Contains(type, DbSet)) && !ownership.OwnsContext(owner))
        {
            Report(context, Context);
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
        if ((Contains(type, DbContext) || Contains(type, DbSet)) && !ownership.OwnsContext(owner))
        {
            return Context;
        }

        if ((IsConnectionType(type) && !ownership.IsCheckout(owner))
            || (Contains(type, ConnectionFactory) && !ownership.IsCheckout(owner) && !ownership.IsConfigurationOwner(owner)))
        {
            return Connection;
        }

        bool applicationSurface = !ownership.IsInfrastructure(owner);
        return applicationSurface && (Contains(type, DbSet)
            || Contains(type, "System.Linq.IQueryable<T>") || Contains(type, "System.Linq.IQueryable")
            || Contains(type, "OrderPro.BuildingBlocks.Infrastructure.Data.Queries.IDapperQueryExecutor<TModule>"))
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

    private static bool IsConnectionType(ITypeSymbol? type) => Contains(type, DbConnection)
        || Contains(type, "System.Data.Common.DbCommand") || Contains(type, "System.Data.IDbConnection")
        || Contains(type, "System.Data.IDbCommand");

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
        private readonly string checkout = Get(options, "checkout_owner");
        private readonly ImmutableHashSet<string> contexts = Get(options, "context_owners").Split('|')
            .Select(name => name.Trim()).Where(name => name.Length != 0)
            .ToImmutableHashSet(System.StringComparer.Ordinal);

        internal bool IsCheckout(string? owner) => owner == checkout;
        internal bool IsConfigurationOwner(string? owner) => owner == configuration;
        internal bool OwnsContext(string? owner) => owner is not null && contexts.Contains(owner);
        internal bool IsInfrastructure(string owner) =>
            module.Length != 0 && owner.StartsWith(module + ".Infrastructure.", System.StringComparison.Ordinal);

        private static string Get(AnalyzerConfigOptions config, string key) =>
            config.TryGetValue("orderpro_persistence_" + key, out string? value) ? value.Trim() : "";
    }
}
