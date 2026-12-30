using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using OrderPro.BuildingBlocks.Analyzers;

namespace OrderPro.Modules.Customers.ArchitectureTests.Layers;

public sealed partial class PersistenceEnforcementTests
{
    [Theory]
    [InlineData("return r.IdempotencyKey.Trim();", "Trim")]
    [InlineData("return r.IdempotencyKey?.Trim();", "Trim")]
    [InlineData("return (r.IdempotencyKey ?? string.Empty).TrimStart();", "TrimStart")]
    [InlineData("return r.IdempotencyKey.TrimEnd();", "TrimEnd")]
    [InlineData("return r.IdempotencyKey.ToLowerInvariant();", "ToLowerInvariant")]
    [InlineData("return r.IdempotencyKey.ToUpperInvariant();", "ToUpperInvariant")]
    [InlineData("return r.IdempotencyKey.Substring(0, 160);", "Substring")]
    [InlineData("return r.IdempotencyKey[..160];", "[..160]")]
    [InlineData("return r.IdempotencyKey.Replace(\" \", \"\");", "Replace")]
    [InlineData("var local = r.IdempotencyKey; return local.Trim();", "Trim")]
    [InlineData("string local; local = r.IdempotencyKey; return local.Trim();", "Trim")]
    [InlineData("return string.IsNullOrEmpty(r.IdempotencyKey);", "IsNullOrEmpty")]
    [InlineData("return string.IsNullOrWhiteSpace(r.IdempotencyKey);", "IsNullOrWhiteSpace")]
    [InlineData("return r.IdempotencyKey.Length > 160;", "Length")]
    [InlineData("return r.IdempotencyKey.Length is 0 or > 160;", "Length")]
    [InlineData("return r.IdempotencyKey.Length <= IdempotencyKey.MaxLength;", "Length")]
    [InlineData("return r.IdempotencyKey.Trim().Length > 160;", "Trim")]
    [InlineData("string Clean(string input) => input.Trim(); return Clean(r.IdempotencyKey);", "Clean")]
    [InlineData("string Clean(string input) => input[..160]; return Clean(r.IdempotencyKey);", "Clean")]
    [InlineData("string GetKey(Request value) => value.IdempotencyKey; return GetKey(r).Trim();", "Trim")]
    public async Task Key_policy_prohibits_manual_processing(string body, string location)
    {
        ImmutableArray<Diagnostic> diagnostics = await AnalyzeTechnicalAsync("public class Probe { public object Run(Request r) { " + body + " } }");
        ExpectTechnical(diagnostics, "OPP014", location);
    }

    [Fact]
    public async Task Expression_bodied_wrapper_is_detected()
    {
        ImmutableArray<Diagnostic> diagnostics = await AnalyzeTechnicalAsync("public class Probe { private static string Clean(string value) => value.Trim(); public string Run(Request r) => Clean(r.IdempotencyKey); }");
        ExpectTechnical(diagnostics, "OPP014", "Clean(r.IdempotencyKey)");
    }

    [Theory]
    [InlineData("RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);")]
    [InlineData("RuleFor(x => x.IdempotencyKey).MaximumLength(IdempotencyKey.MaxLength);")]
    [InlineData("RuleFor(x => x.IdempotencyKey).Must(value => value.Length <= 160);")]
    [InlineData("RuleFor(x => x.IdempotencyKey).Must(value => !string.IsNullOrWhiteSpace(value));")]
    [InlineData("RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey().MaximumLength(160);")]
    [InlineData("RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey().Must(value => value.Length <= 160);")]
    public async Task Validator_requires_actual_shared_extension(string statement)
    {
        ImmutableArray<Diagnostic> diagnostics = await AnalyzeTechnicalAsync("public sealed class Probe : AbstractValidator<Request> { public Probe() { " + statement + " } }");
        ExpectTechnical(diagnostics, "OPP015", "RuleFor");
    }

    [Fact]
    public async Task Nested_rule_and_fake_extension_do_not_bypass_policy()
    {
        ImmutableArray<Diagnostic> diagnostics = await AnalyzeTechnicalAsync("""
            public static class Fake {
                public static IRuleBuilderOptions<T, string> ValidIdempotencyKey<T>(this IRuleBuilder<T, string> rule) => rule.NotEmpty();
            }
            public sealed class Probe : AbstractValidator<Batch> {
                public Probe() { RuleForEach(x => x.Items).ChildRules(item => item.RuleFor(r => r.IdempotencyKey).ValidIdempotencyKey()); }
            }
            """);
        ExpectTechnical(diagnostics, "OPP015", "RuleFor");
    }

    [Theory]
    [InlineData("IdempotencyKey", "160")]
    [InlineData("IdempotencyKey", "80 + 80")]
    [InlineData("IdempotencyKey", "IdempotencyIdentity.MaxScopeLength")]
    [InlineData("RegistrationFingerprint", "64")]
    [InlineData("RegistrationFingerprint", "LocalCapacity")]
    public async Task Ef_mapping_requires_exact_authoritative_symbol(string property, string capacity)
    {
        string code = "public class Probe { private const int LocalCapacity = 64; public void Configure(EntityTypeBuilder<Request> builder) { builder.Property(x => x." + property + ").HasMaxLength(" + capacity + "); } }";
        ExpectTechnical(await AnalyzeTechnicalAsync(code, infrastructure: true), "OPP016", "HasMaxLength");
    }

    [Theory]
    [InlineData("OperationName", 100)]
    [InlineData("ScopeKey", 160)]
    [InlineData("Fingerprint", 64)]
    [InlineData("Result", 2000)]
    public async Task Receipt_mapping_literal_is_rejected(string property, int size)
    {
        string code = "public class Probe { public void Configure(EntityTypeBuilder<IdempotencyRecord> builder) { builder.Property(x => x." + property + ").HasMaxLength(" + size + "); } }";
        ExpectTechnical(await AnalyzeTechnicalAsync(code, infrastructure: true), "OPP016", "HasMaxLength");
    }

    [Theory]
    [InlineData("return \"v2:\" + value;", "v2:")]
    [InlineData("return string.Concat(\"v2:\", value);", "Concat")]
    [InlineData("return $\"v2:{value}\";", "v2:")]
    [InlineData("return Convert.ToBase64String(new byte[32]);", "ToBase64String")]
    [InlineData("return Convert.ToHexString(new byte[32]);", "ToHexString")]
    public async Task Technical_fingerprint_encoding_and_version_are_owned(string body, string location)
    {
        ExpectTechnical(await AnalyzeTechnicalAsync("public class Probe { public string IdempotencyFingerprint(string value) { " + body + " } }"), "OPP017", location);
    }

    [Fact]
    public async Task Version_recognition_of_explicit_fingerprint_helper_is_shared()
    {
        ExpectTechnical(await AnalyzeTechnicalAsync("public class Probe { public bool IsIdempotencyFingerprint(string value) => value.StartsWith(\"v2:\", StringComparison.Ordinal); }"), "OPP017", "StartsWith");
    }

    [Fact]
    public async Task Matching_a_business_registration_fingerprint_is_shared()
    {
        ExpectTechnical(await AnalyzeTechnicalAsync("public class Probe { public bool Run(Request r, string expected) => string.Equals(r.RegistrationFingerprint, expected, StringComparison.Ordinal); }"), "OPP017", "Equals");
    }

    [Fact]
    public async Task Positive_paths_and_unrelated_lookalikes_are_not_rejected()
    {
        ImmutableArray<Diagnostic> diagnostics = await AnalyzeTechnicalAsync("""
            public class Probe {
                public object Run(Request r, string key) {
                    _ = r.Name.Trim(); _ = key.Trim(); _ = r.Name.Length > 160;
                    _ = IdempotencyKey.TryCreate(r.IdempotencyKey, out var canonical);
                    _ = Guid.Empty; _ = Guid.NewGuid().ToString("D"); _ = Convert.ToBase64String(new byte[10]);
                    return "v2:" + r.Name;
                }
            }
            public sealed class Direct : AbstractValidator<Request> {
                public Direct() { RuleFor(x => x.Name).NotEmpty().MaximumLength(160); RuleFor(x => x.IdempotencyKey).Cascade(CascadeMode.Stop).ValidIdempotencyKey().WithName("Key").WithErrorCode("fixture").WithMessage("fixture").Must(value => value != "business-reserved").When(x => x.Name != ""); }
            }
            public sealed class Nested : AbstractValidator<Batch> {
                public Nested() { RuleForEach(x => x.Items).ChildRules(item => item.RuleFor(r => r.IdempotencyKey).ValidIdempotencyKey()); }
            }
            """);
        Assert.Empty(diagnostics);
        Assert.Empty(await AnalyzeTechnicalAsync("""
            public class Probe {
                public void Configure(EntityTypeBuilder<Request> builder) {
                    builder.Property(x => x.IdempotencyKey).HasMaxLength(IdempotencyKey.MaxLength);
                    builder.Property(x => x.RegistrationFingerprint).HasMaxLength(IdempotencyFingerprintCapacity.MaxLength);
                    builder.Property(x => x.Name).HasMaxLength(160);
                }
            }
            """, infrastructure: true));
    }

    [Theory]
    [InlineData("MaxLength(160)")]
    [InlineData("StringLength(160)")]
    [InlineData("MaxLength(IdempotencyFingerprintCapacity.MaxLength)")]
    public async Task Key_attribute_requires_own_authoritative_capacity(string attribute)
    {
        ExpectTechnical(await AnalyzeTechnicalAsync("public class Probe { [System.ComponentModel.DataAnnotations." + attribute + "] public string IdempotencyKey { get; set; } = \"\"; }"), "OPP016", attribute);
    }

    [Fact]
    public async Task Technical_attribute_can_use_exact_key_capacity()
    {
        Assert.Empty(await AnalyzeTechnicalAsync("public class Probe { [System.ComponentModel.DataAnnotations.MaxLength(OrderPro.BuildingBlocks.Domain.IdempotencyKey.MaxLength)] public string IdempotencyKey { get; set; } = \"\"; }"));
    }

    [Fact]
    public async Task Independent_module_is_opt_in_only_and_existing_diagnostics_remain_active()
    {
        const string body = "public class Probe { public string Run(Request r) => r.IdempotencyKey.Trim(); }";
        ExpectTechnical(await AnalyzeTechnicalAsync(body, module: "OrderPro.Modules.Probe"), "OPP014", "Trim");
        Assert.Empty(await AnalyzeTechnicalAsync(body, enabled: false, module: "OrderPro.Modules.Probe"));
        ImmutableArray<Diagnostic> oldRules = await AnalyzeTechnicalAsync("public class Probe { public void Run(DbContext db) => db.SaveChanges(); }", enabled: false, module: "OrderPro.Modules.Probe");
        Assert.Contains(oldRules, d => d.Id == "OPP001");
    }

    [Fact]
    public async Task Explicit_parameter_capacity_uses_shared_owner()
    {
        ExpectTechnical(await AnalyzeTechnicalAsync("public class Probe { public void Run(Request r) { var p = new Dapper.DynamicParameters(); p.Add(\"key\", r.IdempotencyKey, size: 160); } }", infrastructure: true), "OPP016", "Add");
        Assert.Empty(await AnalyzeTechnicalAsync("public class Probe { public void Run(Request r) { var p = new Dapper.DynamicParameters(); p.Add(\"key\", r.IdempotencyKey, size: IdempotencyKey.MaxLength); } }", infrastructure: true));
    }

    [Fact]
    public void Actual_validator_inventory_and_shared_mapping_sources_do_not_drift()
    {
        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "OrderPro.slnx")))
        {
            root = root.Parent;
        }
        Assert.NotNull(root);
        CancellationToken ct = TestContext.Current.CancellationToken;
        string application = Path.Combine(root.FullName, "src", "Modules", "Customers", "src", "OrderPro.Modules.Customers.Application");
        string[] required = ["AdjustCustomerCredit", "CreateCustomer", "UpdateCustomer", "SetCustomerCreditLimit", "CreateStore", "UpdateStore",
            "MapStoreVendorBranch", "ImportCustomers", "ImportStores", "ImportStoreVendorBranches"];
        foreach (string name in required)
        {
            string file = Assert.Single(Directory.EnumerateFiles(application, name + "CommandValidator.cs", SearchOption.AllDirectories));
            SyntaxNode syntax = CSharpSyntaxTree.ParseText(File.ReadAllText(file), cancellationToken: ct).GetRoot(ct);
            Assert.Contains(syntax.DescendantNodes().OfType<InvocationExpressionSyntax>(), call =>
                call.Expression is MemberAccessExpressionSyntax member && member.Name.Identifier.ValueText == "ValidIdempotencyKey"
                && member.Expression is InvocationExpressionSyntax selector
                && selector.DescendantNodes().OfType<MemberAccessExpressionSyntax>().Any(property => property.Name.Identifier.ValueText == "IdempotencyKey"));
        }

        string shared = Path.Combine(root.FullName, "src", "BuildingBlocks", "OrderPro.BuildingBlocks.Infrastructure", "Messaging", "Unified", "ModuleMessagingModel.cs");
        SyntaxNode model = CSharpSyntaxTree.ParseText(File.ReadAllText(shared), cancellationToken: ct).GetRoot(ct);
        (string Property, string Owner)[] mappings =
        [
            ("IdempotencyKey", "IdempotencyKey.MaxLength"), ("OperationName", "IdempotencyIdentity.MaxOperationLength"),
            ("ScopeKey", "IdempotencyIdentity.MaxScopeLength"), ("Fingerprint", "IdempotencyFingerprintCapacity.MaxLength"),
            ("Result", "IdempotencyCompletion.MaxPayloadLength")
        ];
        foreach ((string property, string owner) in mappings)
        {
            InvocationExpressionSyntax mapping = Assert.Single(model.DescendantNodes().OfType<InvocationExpressionSyntax>(), call =>
                call.Expression is MemberAccessExpressionSyntax member && member.Name.Identifier.ValueText == "HasMaxLength"
                && member.Expression is InvocationExpressionSyntax selector
                && selector.DescendantNodes().OfType<MemberAccessExpressionSyntax>().Any(p => p.Name.Identifier.ValueText == property));
            Assert.Equal(owner, Assert.Single(mapping.ArgumentList.Arguments).Expression.ToString());
        }
    }

    private static void ExpectTechnical(ImmutableArray<Diagnostic> diagnostics, string id, string source)
    {
        Assert.Contains(diagnostics, d => d.Id == id && d.Severity == DiagnosticSeverity.Error
            && d.Location.SourceTree!.GetText().ToString(d.Location.SourceSpan).Contains(source, StringComparison.Ordinal));
        Assert.DoesNotContain(diagnostics, d => d.Id == "AD0001");
    }

    private static async Task<ImmutableArray<Diagnostic>> AnalyzeTechnicalAsync(string member, bool enabled = true, bool infrastructure = false, string module = "OrderPro.Modules.Customers")
    {
        string assembly = module + (infrastructure ? ".Infrastructure" : ".Application");
        string source = """
            using System;
            using System.Collections.Generic;
            using FluentValidation;
            using Microsoft.EntityFrameworkCore;
            using Microsoft.EntityFrameworkCore.Metadata.Builders;
            using OrderPro.BuildingBlocks.Application.Validation;
            using OrderPro.BuildingBlocks.Application.Idempotency;
            using OrderPro.BuildingBlocks.Domain;
            using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
            """ + "\nnamespace " + assembly + " { public sealed record Request(string IdempotencyKey, string RegistrationFingerprint, string Name); public sealed record Batch(List<Request> Items); " + member + " }";
        CSharpCompilation compilation = Compile(assembly, source,
            [MetadataReference.CreateFromFile(typeof(FluentValidation.AbstractValidator<>).Assembly.Location),
             MetadataReference.CreateFromFile(typeof(OrderPro.BuildingBlocks.Application.Validation.IdempotencyKeyValidationExtensions).Assembly.Location),
             MetadataReference.CreateFromFile(typeof(OrderPro.BuildingBlocks.Domain.IdempotencyKey).Assembly.Location),
             MetadataReference.CreateFromFile(typeof(OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified.IdempotencyRecord).Assembly.Location)]);
        CancellationToken ct = TestContext.Current.CancellationToken;
        Assert.DoesNotContain(compilation.GetDiagnostics(ct), diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        var options = new AnalyzerOptions([], new PilotConfig(true, enabled, module: module));
        return await compilation.WithAnalyzers([new PersistenceAnalyzer()], options).GetAnalyzerDiagnosticsAsync(ct);
    }
}
