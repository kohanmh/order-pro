using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using OrderPro.BuildingBlocks.Analyzers;

namespace OrderPro.Modules.MarketingIntel.ArchitectureTests.Layers;

public sealed class MarketingIntelAnalyzerAcceptanceTests
{
    [Theory]
    [InlineData("public class Probe { public string Run(Request r) => r.IdempotencyKey.Trim(); }", false, "OPP014")]
    [InlineData("public sealed class Probe : AbstractValidator<Request> { public Probe() { RuleFor(x => x.IdempotencyKey).MaximumLength(160); } }", false, "OPP015")]
    [InlineData("public class Probe { public void Run(EntityTypeBuilder<Request> builder) { builder.Property(x => x.IdempotencyKey).HasMaxLength(160); } }", true, "OPP016")]
    [InlineData("public class Probe { public string IdempotencyFingerprint(string value) => \"v2:\" + value; }", false, "OPP017")]
    [InlineData("public class Probe(IBusinessIdempotencyStore<MarketingIntelWriteModule> raw) { public object Run() => raw; }", false, "OPP013")]
    [InlineData("public sealed class ForeignMarker; public class Probe(IBusinessIdempotency<ForeignMarker> executor) { public object Run() => executor; }", false, "OPP010")]
    [InlineData("public class Probe(IBusinessIdempotency<MarketingIntelWriteModule> executor) { public Task<Result> Run(IdempotencyExecution<MarketingIntelWriteModule, Result> op) => executor.ExecuteAsync(op, _ => Task.FromResult(Result.Success()), default); public object Normal(Request r) => IdempotencyKey.TryCreate(r.IdempotencyKey, out var key) ? key : r.Name.Trim(); } public sealed class Validator : AbstractValidator<Request> { public Validator() { RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey(); } }", false, "")]
    [InlineData("public class Probe { public void Run(EntityTypeBuilder<Request> builder) { builder.Property(x => x.IdempotencyKey).HasMaxLength(IdempotencyKey.MaxLength); } }", true, "")]
    public async Task Actual_marketingintel_opt_in_rejects_bypasses_and_accepts_real_shared_symbols(string member, bool infrastructure, string expected)
    {
        const string module = "OrderPro.Modules.MarketingIntel";
        string assembly = module + (infrastructure ? ".Infrastructure" : ".Application");
        string source = """
            using System;
            using System.Threading.Tasks;
            using FluentValidation;
            using Microsoft.EntityFrameworkCore.Metadata.Builders;
            using OrderPro.BuildingBlocks.Application.Validation;
            using OrderPro.BuildingBlocks.Application.Idempotency;
            using OrderPro.BuildingBlocks.Domain;
            using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
            namespace OrderPro.Modules.MarketingIntel.Application.Abstractions.Data { public sealed class MarketingIntelWriteModule; }
            """ + "\nnamespace " + assembly + " { public sealed record Request(string IdempotencyKey, string Name); " + member + " }";
        string runtime = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!;
        IEnumerable<MetadataReference> references = runtime.Split(Path.PathSeparator)
            .Append(typeof(Microsoft.EntityFrameworkCore.DbContext).Assembly.Location)
            .Append(typeof(FluentValidation.AbstractValidator<>).Assembly.Location)
            .Append(typeof(OrderPro.BuildingBlocks.Application.Validation.IdempotencyKeyValidationExtensions).Assembly.Location)
            .Append(typeof(OrderPro.BuildingBlocks.Domain.IdempotencyKey).Assembly.Location)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(path => !Path.GetFileName(path).StartsWith("OrderPro.Modules.MarketingIntel.", StringComparison.Ordinal))
            .Select(path => MetadataReference.CreateFromFile(path));
        CancellationToken ct = TestContext.Current.CancellationToken;
        var compilation = CSharpCompilation.Create(assembly, [CSharpSyntaxTree.ParseText(source, cancellationToken: ct)], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        Assert.DoesNotContain(compilation.GetDiagnostics(ct), diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);

        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "OrderPro.slnx"))) { root = root.Parent; }
        Assert.NotNull(root);
        string config = Path.Combine(root.FullName, "src", "Modules", "MarketingIntel", "src", "MarketingIntelPersistence.globalconfig");
        var values = (await File.ReadAllLinesAsync(config, ct)).Where(line => line.Contains('='))
            .Select(line => line.Split('=', 2)).ToDictionary(parts => parts[0].Trim(), parts => parts[1].Trim(), StringComparer.Ordinal);
        var options = new AnalyzerOptions([], new OptionsProvider(values));
        ImmutableArray<Diagnostic> diagnostics = await compilation.WithAnalyzers([new PersistenceAnalyzer()], options).GetAnalyzerDiagnosticsAsync(ct);
        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Id == "AD0001");
        if (expected.Length == 0)
        {
            Assert.Empty(diagnostics);
        }
        else
        {
            Assert.Contains(diagnostics, diagnostic => diagnostic.Id == expected && diagnostic.Severity == DiagnosticSeverity.Error);
        }
    }

    private sealed class OptionsProvider(Dictionary<string, string> values) : AnalyzerConfigOptionsProvider
    {
        public override AnalyzerConfigOptions GlobalOptions { get; } = new ModuleOptions(values);
        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => GlobalOptions;
        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => GlobalOptions;
    }

    private sealed class ModuleOptions(Dictionary<string, string> values) : AnalyzerConfigOptions
    {
        public override bool TryGetValue(string key, out string value) => values.TryGetValue(key, out value!);
    }
}
