using System.Text.RegularExpressions;
using FluentAssertions;

namespace OrderPro.ArchitectureTests.Layers;

public sealed class FieldSalesSchemaBoundaryTests
{
    private static readonly Regex ForeignOrderingSchema = new(
        @"\[ordering\]",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    [Fact]
    public void FieldSalesApplication_ShouldNotEmbed_OrderingSchemaSql()
    {
        string? applicationRoot = LocateApplicationRoot();
        applicationRoot.Should().NotBeNull("FieldSales.Application source tree should be discoverable");
        string root = applicationRoot ?? throw new InvalidOperationException("missing application root");

        string[] offenders =
        [
            .. Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
                .Where(path => ForeignOrderingSchema.IsMatch(File.ReadAllText(path)))
                .Select(path => Path.GetRelativePath(root, path))
        ];

        offenders.Should().BeEmpty(
            "FieldSales.Application must not embed SQL against [ordering]; order data stays behind IOrderingVisitOrdersApi");
    }

    [Fact]
    public void GetVisitActivitiesQueryHandler_ShouldCall_OrderingPublicApi()
    {
        string? applicationRoot = LocateApplicationRoot();
        applicationRoot.Should().NotBeNull();
        string root = applicationRoot ?? throw new InvalidOperationException("missing application root");

        string handlerPath = Path.Combine(
            root,
            "Visits",
            "Queries",
            "GetVisitActivities",
            "GetVisitActivitiesQueryHandler.cs");
        File.Exists(handlerPath).Should().BeTrue();

        string source = File.ReadAllText(handlerPath);
        source.Should().Contain("IOrderingVisitOrdersApi");
        source.Should().Contain("GetVisitOrderSummariesAsync");
        ForeignOrderingSchema.IsMatch(source).Should().BeFalse();
    }

    private static string? LocateApplicationRoot()
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);
        while (current is not null)
        {
            string candidate = Path.Combine(
                current.FullName,
                "src",
                "Modules",
                "FieldSales",
                "src",
                "OrderPro.Modules.FieldSales.Application");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }

            current = current.Parent;
        }

        return null;
    }
}
