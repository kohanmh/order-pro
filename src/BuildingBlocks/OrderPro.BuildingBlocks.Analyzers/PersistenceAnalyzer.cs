using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace OrderPro.BuildingBlocks.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PersistenceAnalyzer : DiagnosticAnalyzer
{
    private const string Infrastructure = "OrderPro.Modules.Customers.Infrastructure.";
    private const string Composition = Infrastructure + "DependencyInjection";
    private const string Checkout = Infrastructure + "Stores.CheckoutStoreLease";
    private const string DbContext = "Microsoft.EntityFrameworkCore.DbContext";
    private const string DbConnection = "System.Data.Common.DbConnection";
    private const string DbSet = "Microsoft.EntityFrameworkCore.DbSet<TEntity>";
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
        context.RegisterOperationAction(AnalyzeOperation, OperationKind.Invocation, OperationKind.MethodReference,
            OperationKind.ObjectCreation, OperationKind.PropertyReference, OperationKind.Conversion, OperationKind.VariableDeclarator);
        context.RegisterSymbolAction(AnalyzeSignature, SymbolKind.Field, SymbolKind.Property, SymbolKind.Method, SymbolKind.Event);
    }

    private static void AnalyzeOperation(OperationAnalysisContext context)
    {
        IOperation operation = context.Operation;
        string? owner = context.ContainingSymbol.ContainingType?.ToDisplayString();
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
            else if (ns == "Dapper" && !(owner == Checkout && name == "ExecuteScalarAsync"))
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
                    or "Commit" or "CommitAsync" or "Rollback" or "RollbackAsync" && owner != Checkout)
            {
                Report(context, Transaction);
            }
            else if (name == "GetConnectionString" && owner != Composition && operation is IInvocationOperation config
                && config.Arguments.Any(argument => IsWriteCredential(argument.Value.ConstantValue)))
            {
                Report(context, WriteQuery);
            }
            else if (name == "AddModuleReadPersistence" && operation is IInvocationOperation registration
                && registration.Arguments.Any(argument => argument.Parameter?.Name == "primaryConnectionName"
                    && IsWriteCredential(argument.Value.ConstantValue)))
            {
                Report(context, WriteQuery);
            }
        }

        if (operation is IObjectCreationOperation && operation.Type?.ToDisplayString() == "System.Transactions.TransactionScope")
        {
            Report(context, Transaction);
        }
        else if (operation is IPropertyReferenceOperation property
            && property.Property.ContainingNamespace.ToDisplayString() == "Microsoft.Extensions.Configuration"
            && owner != Composition && property.Arguments.Any(argument => IsWriteCredential(argument.Value.ConstantValue)))
        {
            Report(context, WriteQuery);
        }

        ITypeSymbol? type = operation is IVariableDeclaratorOperation variable ? variable.Symbol.Type : operation.Type;
        if (IsConnectionType(type) && owner != Checkout)
        {
            Report(context, Connection);
        }
        else if ((Inherits(type, DbContext) || Contains(type, DbSet)) && !OwnsContext(owner))
        {
            Report(context, Context);
        }
    }

    private static void AnalyzeSignature(SymbolAnalysisContext context)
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
            DiagnosticDescriptor? rule = SignatureRule(type, owner);
            if (rule is not null)
            {
                context.ReportDiagnostic(Diagnostic.Create(rule, symbol.Locations.FirstOrDefault()));
                return;
            }
        }
    }

    private static DiagnosticDescriptor? SignatureRule(ITypeSymbol type, string owner)
    {
        if (Contains(type, DbContext) && !OwnsContext(owner))
        {
            return Context;
        }

        if (IsConnectionType(type) && owner != Checkout)
        {
            return Connection;
        }

        bool applicationSurface = !owner.StartsWith(Infrastructure, System.StringComparison.Ordinal);
        return applicationSurface && (Contains(type, DbSet)
            || Contains(type, "System.Linq.IQueryable<T>") || Contains(type, "System.Linq.IQueryable")
            || Contains(type, "OrderPro.BuildingBlocks.Application.Data.IDbConnectionFactory")
            || Contains(type, "OrderPro.BuildingBlocks.Infrastructure.Data.Queries.IDapperQueryExecutor<TModule>"))
            ? Leakage : null;
    }

    private static bool IsWriteCredential(Optional<object?> constant) =>
        constant.HasValue && constant.Value is "WriteDatabase" or "CustomersCommandDatabase" or "CustomersMigrationDatabase"
            or "ConnectionStrings:WriteDatabase" or "ConnectionStrings:CustomersCommandDatabase"
            or "ConnectionStrings:CustomersMigrationDatabase";

    private static bool IsConnectionType(ITypeSymbol? type) => Contains(type, DbConnection)
        || Contains(type, "System.Data.Common.DbCommand") || Contains(type, "System.Data.IDbConnection")
        || Contains(type, "System.Data.IDbCommand");

    private static bool OwnsContext(string? owner) => owner is Composition
        or Infrastructure + "Database.CustomersDbContext"
        or Infrastructure + "Database.Commands.CustomersUnitOfWork"
        or Infrastructure + "Database.Commands.CustomersBulkImportSession"
            or Infrastructure + "Database.Commands.CustomersBulkImportSession.Chunk";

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
}
