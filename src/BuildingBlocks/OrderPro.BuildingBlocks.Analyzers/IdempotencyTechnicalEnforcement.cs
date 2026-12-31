using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using System.Collections.Generic;

namespace OrderPro.BuildingBlocks.Analyzers;

public sealed partial class PersistenceAnalyzer
{
    private static readonly DiagnosticDescriptor TechnicalKey = Rule("OPP014", "Centralized idempotency key policy required",
        "Use IdempotencyKey.TryCreate or the shared executor instead of manually normalizing or validating an idempotency key");
    private static readonly DiagnosticDescriptor KeyValidator = Rule("OPP015", "Shared idempotency key validation required",
        "Apply the BuildingBlocks ValidIdempotencyKey extension to the technical key rule");
    private static readonly DiagnosticDescriptor TechnicalCapacity = Rule("OPP016", "Shared idempotency capacity required",
        "Use the authoritative shared capacity for the selected idempotency property");
    private static readonly DiagnosticDescriptor TechnicalFingerprint = Rule("OPP017", "Shared fingerprint policy required",
        "Use BusinessIdempotencyFingerprint generation, recognition or ordinal matching instead of recreating the technical fingerprint");

    // Bounded, intraprocedural provenance. Only known property roles and real library symbols
    // are used as roots; an unrelated local called key or scope is not a technical key.
    private sealed class TechnicalIdempotencyEnforcement(Compilation compilation, string module, IFieldSymbol? ledgerKeyCapacity)
    {
        private const int MaxOperations = 512;
        private const int MaxDepth = 5;
        private readonly INamedTypeSymbol? validator = compilation.GetTypeByMetadataName("FluentValidation.AbstractValidator`1");
        private readonly INamedTypeSymbol? extension = compilation.GetTypeByMetadataName("OrderPro.BuildingBlocks.Application.Validation.IdempotencyKeyValidationExtensions");
        private readonly INamedTypeSymbol? untypedPropertyBuilder = compilation.GetTypeByMetadataName("Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder");
        private readonly INamedTypeSymbol? propertyBuilder = compilation.GetTypeByMetadataName("Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder`1");
        private readonly INamedTypeSymbol? entityBuilder = compilation.GetTypeByMetadataName("Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder`1");
        private readonly INamedTypeSymbol? receipt = compilation.GetTypeByMetadataName("OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified.IdempotencyRecord");
        private readonly INamedTypeSymbol? identity = compilation.GetTypeByMetadataName("OrderPro.BuildingBlocks.Application.Idempotency.IdempotencyIdentity");
        private readonly INamedTypeSymbol? operation = compilation.GetTypeByMetadataName("OrderPro.BuildingBlocks.Application.Idempotency.IdempotencyOperation`1");
        private readonly INamedTypeSymbol? fingerprintPair = compilation.GetTypeByMetadataName("OrderPro.BuildingBlocks.Application.Idempotency.VersionedBusinessFingerprint");
        private readonly IFieldSymbol? keyCapacity = Field(compilation, "OrderPro.BuildingBlocks.Domain.IdempotencyKey", "MaxLength");
        private readonly IFieldSymbol? fingerprintCapacity = Field(compilation, "OrderPro.BuildingBlocks.Application.Idempotency.IdempotencyFingerprintCapacity", "MaxLength");
        private readonly IFieldSymbol? operationCapacity = Field(compilation, "OrderPro.BuildingBlocks.Application.Idempotency.IdempotencyIdentity", "MaxOperationLength");
        private readonly IFieldSymbol? scopeCapacity = Field(compilation, "OrderPro.BuildingBlocks.Application.Idempotency.IdempotencyIdentity", "MaxScopeLength");
        private readonly IFieldSymbol? payloadCapacity = Field(compilation, "OrderPro.BuildingBlocks.Application.Idempotency.IdempotencyCompletion", "MaxPayloadLength");
        private readonly INamedTypeSymbol? maxLengthAttribute = compilation.GetTypeByMetadataName("System.ComponentModel.DataAnnotations.MaxLengthAttribute");
        private readonly INamedTypeSymbol? stringLengthAttribute = compilation.GetTypeByMetadataName("System.ComponentModel.DataAnnotations.StringLengthAttribute");
        private readonly INamedTypeSymbol? dynamicParameters = compilation.GetTypeByMetadataName("Dapper.DynamicParameters");
        private readonly Compilation source = compilation;

        private enum Role { None, Key, Fingerprint, Operation, Scope, Payload }

        internal void Analyze(OperationAnalysisContext context)
        {
            if (context.Operation.IsImplicit)
            {
                return;
            }

            context.CancellationToken.ThrowIfCancellationRequested();
            IOperation node = context.Operation;
            if (node is IInvocationOperation call)
            {
                IMethodSymbol method = call.TargetMethod.ReducedFrom ?? call.TargetMethod;
                if (method.Name == "RuleFor" && SameType(method.ContainingType, validator) && Selection(call) == Role.Key)
                {
                    if (!HasApprovedExtension(call))
                    {
                        Report(context, KeyValidator);
                    }
                    return;
                }
                if (method.Name == "HasMaxLength" && (SameType(method.ContainingType, propertyBuilder) || SameType(method.ContainingType, untypedPropertyBuilder)))
                {
                    Role role = MappingSelection(call, out ITypeSymbol? entityType);
                    // A prefixed business-ledger key has its own physical limit. The approved
                    // symbol applies only to its owning entity, never to a shared receipt.
                    IFieldSymbol? expected = role == Role.Key && ledgerKeyCapacity is not null
                        && SymbolEqualityComparer.Default.Equals(entityType, ledgerKeyCapacity.ContainingType)
                            ? ledgerKeyCapacity : ExpectedCapacity(role);
                    if (role != Role.None && !HasCapacity(call, expected))
                    {
                        Report(context, TechnicalCapacity);
                    }
                    return;
                }
                if (method.Name == "Add" && SameType(method.ContainingType, dynamicParameters))
                {
                    IArgumentOperation? parameterValue = call.Arguments.FirstOrDefault(arg => arg.Parameter?.Name == "value");
                    IArgumentOperation? size = call.Arguments.FirstOrDefault(arg => arg.Parameter?.Name == "size" && !arg.IsImplicit);
                    Role role = RoleOf(parameterValue?.Value, context.CancellationToken);
                    if (role != Role.None && size is not null && !IsNull(size.Value)
                        && (Unwrap(size.Value) is not IFieldReferenceOperation field
                            || !SymbolEqualityComparer.Default.Equals(field.Field, ExpectedCapacity(role))))
                    {
                        Report(context, TechnicalCapacity);
                    }
                    return;
                }
                if (IsStringPolicy(call) && RoleOf(ReceiverOrArgument(call), context.CancellationToken) == Role.Key)
                {
                    Report(context, TechnicalKey);
                    return;
                }
                if (IsManualKeyWrapper(call, context.CancellationToken))
                {
                    Report(context, TechnicalKey);
                    return;
                }
                if (method.ContainingType.SpecialType == SpecialType.System_String
                    && method.Name is "Equals" or "Compare" or "CompareOrdinal" or "StartsWith"
                    && !call.Arguments.Any(arg => IsNull(arg.Value))
                    && (RoleOf(call.Instance, context.CancellationToken) == Role.Fingerprint
                        || call.Arguments.Any(arg => RoleOf(arg.Value, context.CancellationToken) == Role.Fingerprint)))
                {
                    Report(context, TechnicalFingerprint);
                    return;
                }
                if (method.ContainingNamespace.ToDisplayString() == "FluentValidation" && RuleSelection(call) == Role.Key
                    && (method.Name is "MaximumLength" or "MinimumLength" or "Length" or "NotEmpty" or "NotNull"
                        || (method.Name is "Must" or "Custom" && ManuallyChecksKeyLambda(call, context.CancellationToken))))
                {
                    Report(context, KeyValidator);
                    return;
                }
                if (method.ContainingType.SpecialType == SpecialType.System_String && method.Name == "StartsWith"
                    && call.Arguments.Any(arg => IsVersionPrefix(arg.Value)) && IsIdempotencyHashContext(context.ContainingSymbol))
                {
                    Report(context, TechnicalFingerprint);
                    return;
                }
                if (method.ContainingType.SpecialType == SpecialType.System_String && method.Name == "Concat"
                    && call.Arguments.Any(arg => IsVersionPrefix(arg.Value)) && IsIdempotencyHashContext(context.ContainingSymbol))
                {
                    Report(context, TechnicalFingerprint);
                    return;
                }
                if (IsIdempotencyHashContext(context.ContainingSymbol)
                    && method.ContainingType.ToDisplayString() == "System.Convert"
                    && method.Name is "ToBase64String" or "ToHexString" or "ToHexStringLower" or "FromHexString" or "TryFromBase64String" or "TryFromBase64Chars" or "FromBase64String")
                {
                    Report(context, TechnicalFingerprint);
                }
                return;
            }

            if (node is IPropertyReferenceOperation property && property.Property.Name == "Length"
                && property.Property.ContainingType.SpecialType == SpecialType.System_String)
            {
                Role role = RoleOf(property.Instance, context.CancellationToken);
                if (role == Role.Key)
                {
                    Report(context, TechnicalKey);
                }
                else if (role == Role.Fingerprint)
                {
                    Report(context, TechnicalFingerprint);
                }
                else if (role is Role.Payload or Role.Operation or Role.Scope)
                {
                    Report(context, TechnicalCapacity);
                }
            }
            else if (node is IImplicitIndexerReferenceOperation indexer
                && indexer.Argument.Type?.ToDisplayString() == "System.Range"
                && RoleOf(indexer.Instance, context.CancellationToken) == Role.Key)
            {
                Report(context, TechnicalKey);
            }
            else if (node is IBinaryOperation binary)
            {
                if ((binary.OperatorKind is BinaryOperatorKind.Equals or BinaryOperatorKind.NotEquals)
                    && (binary.LeftOperand.Type?.SpecialType == SpecialType.System_String || binary.RightOperand.Type?.SpecialType == SpecialType.System_String)
                    && (RoleOf(binary.LeftOperand, context.CancellationToken) == Role.Fingerprint
                        || RoleOf(binary.RightOperand, context.CancellationToken) == Role.Fingerprint))
                {
                    // Comparing a nullable stored fingerprint with null is a legitimate evidence check.
                    if (!IsNull(binary.LeftOperand) && !IsNull(binary.RightOperand))
                    {
                        Report(context, TechnicalFingerprint);
                    }
                }
                else if (binary.OperatorKind == BinaryOperatorKind.Add && IsVersionPrefix(binary.LeftOperand)
                    && IsIdempotencyHashContext(context.ContainingSymbol))
                {
                    Report(context, TechnicalFingerprint);
                }
            }
            else if (node is IInterpolatedStringOperation interpolation
                && IsIdempotencyHashContext(context.ContainingSymbol)
                && interpolation.Parts.FirstOrDefault() is IInterpolatedStringTextOperation part
                && IsVersionPrefix(part.Text))
            {
                Report(context, TechnicalFingerprint);
            }
        }

        internal void AnalyzeProperty(SymbolAnalysisContext context)
        {
            if (context.Symbol is not IPropertySymbol property)
            {
                return;
            }

            Role role = PropertyRole(property);
            if (role == Role.None)
            {
                return;
            }

            foreach (AttributeData attribute in property.GetAttributes())
            {
                if (!SameType(attribute.AttributeClass, maxLengthAttribute) && !SameType(attribute.AttributeClass, stringLengthAttribute))
                {
                    continue;
                }

                if (attribute.ApplicationSyntaxReference?.GetSyntax(context.CancellationToken) is AttributeSyntax syntax
                    && syntax.ArgumentList?.Arguments.FirstOrDefault() is AttributeArgumentSyntax argument)
                {
                    ISymbol? value = source.GetSemanticModel(syntax.SyntaxTree).GetSymbolInfo(argument.Expression, context.CancellationToken).Symbol;
                    if (ExpectedCapacity(role) is not { } expected || !SymbolEqualityComparer.Default.Equals(value, expected))
                    {
                        context.ReportDiagnostic(Diagnostic.Create(TechnicalCapacity, syntax.GetLocation()));
                    }
                }
            }
        }

        private static bool IsNull(IOperation value) => value.ConstantValue is { HasValue: true, Value: null };

        private static bool IsVersionPrefix(IOperation value)
        {
            if (value.ConstantValue is not { HasValue: true, Value: string text } || text.Length < 3 || text[0] != 'v')
            {
                return false;
            }
            int i = 1;
            while (i < text.Length && char.IsDigit(text[i]))
            {
                i++;
            }
            return i > 1 && i < text.Length && text[i] == ':' && i == text.Length - 1;
        }

        private static IFieldSymbol? Field(Compilation c, string type, string name) =>
            c.GetTypeByMetadataName(type)?.GetMembers(name).OfType<IFieldSymbol>().SingleOrDefault();

        private static bool SameType(INamedTypeSymbol? actual, INamedTypeSymbol? expected) =>
            expected is not null && SymbolEqualityComparer.Default.Equals(actual?.OriginalDefinition, expected);

        private Role PropertyRole(IPropertySymbol property)
        {
            if (property.Type.SpecialType != SpecialType.System_String)
            {
                return Role.None;
            }
            INamedTypeSymbol owner = property.ContainingType;
            bool owned = owner.ContainingAssembly?.Name.StartsWith(module + ".", System.StringComparison.Ordinal) == true;
            if (SameType(owner, receipt))
            {
                return property.Name switch { "IdempotencyKey" => Role.Key, "Fingerprint" => Role.Fingerprint,
                    "OperationName" => Role.Operation, "ScopeKey" => Role.Scope, "Result" => Role.Payload, _ => Role.None };
            }
            if (SameType(owner, identity) || SameType(owner, operation))
            {
                return property.Name switch { "Key" => Role.Key, "Fingerprint" => Role.Fingerprint,
                    "OperationName" => Role.Operation, "ScopeKey" => Role.Scope, _ => Role.None };
            }
            if (SameType(owner, fingerprintPair))
            {
                return property.Name is "Current" or "Previous" ? Role.Fingerprint : Role.None;
            }
            return owned ? property.Name switch
            {
                "IdempotencyKey" => Role.Key,
                "RegistrationFingerprint" or "IdempotencyFingerprint" or "HistoricalFingerprint" => Role.Fingerprint,
                _ => Role.None
            } : Role.None;
        }

        private Role Selection(IInvocationOperation call)
        {
            foreach (IArgumentOperation argument in call.Arguments)
            {
                foreach (IOperation child in argument.Value.DescendantsAndSelf().Take(MaxOperations))
                {
                    if (child is IPropertyReferenceOperation property && PropertyRole(property.Property) is { } role && role != Role.None)
                    {
                        return role;
                    }
                }
            }
            return Role.None;
        }

        private bool HasApprovedExtension(IInvocationOperation rule)
        {
            for (IOperation? parent = rule.Parent; parent is IInvocationOperation or IArgumentOperation or IConversionOperation; parent = parent.Parent)
            {
                if (parent is IInvocationOperation call)
                {
                    IMethodSymbol method = call.TargetMethod.ReducedFrom ?? call.TargetMethod;
                    if (method.Name == "ValidIdempotencyKey" && SameType(method.ContainingType, extension))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private static IOperation? Receiver(IInvocationOperation call) => call.Instance
            ?? (call.TargetMethod.IsExtensionMethod ? call.Arguments.FirstOrDefault()?.Value : null);

        private Role RuleSelection(IInvocationOperation call)
        {
            IOperation? receiver = Receiver(call);
            for (int i = 0; i < MaxDepth && Unwrap(receiver) is IInvocationOperation prior; i++)
            {
                if (prior.TargetMethod.Name == "RuleFor" && SameType(prior.TargetMethod.ContainingType, validator))
                {
                    return HasApprovedExtension(prior) ? Selection(prior) : Role.None;
                }
                receiver = Receiver(prior);
            }
            return Role.None;
        }

        private Role MappingSelection(IInvocationOperation call, out ITypeSymbol? entityType)
        {
            entityType = null;
            IOperation? receiver = Receiver(call);
            for (int i = 0; i < MaxDepth && Unwrap(receiver) is IInvocationOperation prior; i++)
            {
                if (prior.TargetMethod.Name == "Property" && SameType(prior.TargetMethod.ContainingType, entityBuilder))
                {
                    entityType = prior.TargetMethod.ContainingType.TypeArguments[0];
                    return Selection(prior);
                }
                receiver = Receiver(prior);
            }
            return Role.None;
        }

        private static bool HasCapacity(IInvocationOperation call, IFieldSymbol? expected) =>
            expected is not null && call.Arguments.Any(a => Unwrap(a.Value) is IFieldReferenceOperation field
                && SymbolEqualityComparer.Default.Equals(field.Field, expected));

        private IFieldSymbol? ExpectedCapacity(Role role) => role switch
        {
            Role.Key => keyCapacity, Role.Fingerprint => fingerprintCapacity, Role.Operation => operationCapacity,
            Role.Scope => scopeCapacity, Role.Payload => payloadCapacity, _ => null
        };

        private static bool IsStringPolicy(IInvocationOperation call) =>
            call.TargetMethod.ContainingType.SpecialType == SpecialType.System_String
            && call.TargetMethod.Name is "Trim" or "TrimStart" or "TrimEnd" or "ToLower" or "ToUpper"
                or "ToLowerInvariant" or "ToUpperInvariant" or "Substring" or "Replace" or "Remove"
                or "IsNullOrWhiteSpace" or "IsNullOrEmpty";

        private static IOperation? ReceiverOrArgument(IInvocationOperation call) => call.Instance ?? call.Arguments.FirstOrDefault()?.Value;

        private static IOperation? Unwrap(IOperation? value)
        {
            while (value is IConversionOperation conversion)
            {
                value = conversion.Operand;
            }
            return value;
        }

        private Role RoleOf(IOperation? value, System.Threading.CancellationToken ct, int depth = 0, IParameterSymbol? bound = null)
        {
            if (depth >= MaxDepth || value is null)
            {
                return Role.None;
            }
            ct.ThrowIfCancellationRequested();
            switch (Unwrap(value))
            {
                case IPropertyReferenceOperation property:
                    return PropertyRole(property.Property);
                case IConditionalAccessInstanceOperation instance:
                    for (IOperation? parent = instance.Parent; parent is not null; parent = parent.Parent)
                    {
                        if (parent is IConditionalAccessOperation access)
                        {
                            return RoleOf(access.Operation, ct, depth + 1, bound);
                        }
                    }
                    break;
                case ICoalesceOperation coalesce:
                    Role left = RoleOf(coalesce.Value, ct, depth + 1, bound);
                    return left != Role.None ? left : RoleOf(coalesce.WhenNull, ct, depth + 1, bound);
                case IConditionalOperation conditional:
                    Role whenTrue = RoleOf(conditional.WhenTrue, ct, depth + 1, bound);
                    return whenTrue != Role.None ? whenTrue : RoleOf(conditional.WhenFalse, ct, depth + 1, bound);
                case IInvocationOperation call when IsStringPolicy(call):
                    return RoleOf(ReceiverOrArgument(call), ct, depth + 1, bound);
                case IInvocationOperation helper when helper.TargetMethod.ReturnType.SpecialType == SpecialType.System_String
                    && SymbolEqualityComparer.Default.Equals(helper.TargetMethod.ContainingAssembly, source.Assembly)
                    && helper.TargetMethod.DeclaringSyntaxReferences.Length == 1:
                    SyntaxNode declaration = helper.TargetMethod.DeclaringSyntaxReferences[0].GetSyntax(ct);
                    IOperation? body = source.GetSemanticModel(declaration.SyntaxTree).GetOperation(declaration, ct);
                    if (body is not null)
                    {
                        foreach (IReturnOperation returned in body.DescendantsAndSelf().Take(MaxOperations).OfType<IReturnOperation>())
                        {
                            Role returnedRole = RoleOf(returned.ReturnedValue, ct, depth + 1, bound);
                            if (returnedRole != Role.None)
                            {
                                return returnedRole;
                            }
                        }
                    }
                    break;
                case IParameterReferenceOperation parameter when bound is not null && SymbolEqualityComparer.Default.Equals(parameter.Parameter, bound):
                    return Role.Key;
                case ILocalReferenceOperation local:
                    IOperation? root = local;
                    while (root.Parent is not null) { root = root.Parent; }
                    IOperation? assigned = null;
                    foreach (IOperation candidate in root.DescendantsAndSelf().Take(MaxOperations))
                    {
                        if (candidate.Syntax.SpanStart >= local.Syntax.SpanStart) { continue; }
                        if (candidate is IVariableDeclaratorOperation declarator && SymbolEqualityComparer.Default.Equals(declarator.Symbol, local.Local))
                        { assigned = declarator.Initializer?.Value; }
                        else if (candidate is ISimpleAssignmentOperation assignment && assignment.Target is ILocalReferenceOperation target
                            && SymbolEqualityComparer.Default.Equals(target.Local, local.Local))
                        { assigned = assignment.Value; }
                    }
                    return RoleOf(assigned, ct, depth + 1, bound);
            }
            return Role.None;
        }

        private bool ManuallyChecksKeyLambda(IInvocationOperation call, System.Threading.CancellationToken ct)
        {
            foreach (IAnonymousFunctionOperation lambda in call.Arguments.SelectMany(arg =>
                         arg.Value.DescendantsAndSelf().Take(MaxOperations)).OfType<IAnonymousFunctionOperation>())
            {
                foreach (IParameterSymbol parameter in lambda.Symbol.Parameters.Where(p => p.Type.SpecialType == SpecialType.System_String))
                {
                    if (UsesManualKeyPolicy(lambda.Body, parameter, ct))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private bool UsesManualKeyPolicy(IOperation body, IParameterSymbol parameter, System.Threading.CancellationToken ct)
        {
            foreach (IOperation candidate in body.DescendantsAndSelf().Take(MaxOperations))
            {
                if (candidate is IInvocationOperation nested && IsStringPolicy(nested)
                    && RoleOf(ReceiverOrArgument(nested), ct, bound: parameter) == Role.Key)
                {
                    return true;
                }
                if (candidate is IPropertyReferenceOperation property && property.Property.Name == "Length"
                    && RoleOf(property.Instance, ct, bound: parameter) == Role.Key)
                {
                    return true;
                }
                if (candidate is IImplicitIndexerReferenceOperation indexer && indexer.Argument.Type?.ToDisplayString() == "System.Range"
                    && RoleOf(indexer.Instance, ct, bound: parameter) == Role.Key)
                {
                    return true;
                }
            }
            return false;
        }

        private bool IsManualKeyWrapper(IInvocationOperation call, System.Threading.CancellationToken ct)
        {
            IMethodSymbol method = call.TargetMethod;
            if (!SymbolEqualityComparer.Default.Equals(method.ContainingAssembly, source.Assembly) || method.DeclaringSyntaxReferences.Length != 1)
            {
                return false;
            }
            foreach (IArgumentOperation arg in call.Arguments)
            {
                if (arg.Parameter is null || arg.Value.Type?.SpecialType != SpecialType.System_String || RoleOf(arg.Value, ct) != Role.Key)
                { continue; }
                SyntaxNode syntax = method.DeclaringSyntaxReferences[0].GetSyntax(ct);
                IOperation? body = source.GetSemanticModel(syntax.SyntaxTree).GetOperation(syntax, ct);
                if (body is null) { continue; }
                if (UsesManualKeyPolicy(body, arg.Parameter, ct))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
