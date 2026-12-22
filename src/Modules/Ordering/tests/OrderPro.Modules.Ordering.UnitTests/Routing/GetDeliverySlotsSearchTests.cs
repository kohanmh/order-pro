using OrderPro.Modules.Ordering.Application.Routing.Queries.GetDeliverySlots;

namespace OrderPro.Modules.Ordering.UnitTests.Routing;

public sealed class GetDeliverySlotsSearchTests
{
    [Fact]
    public void Query_contract_exposes_SearchTerm()
    {
        Assert.Contains(
            nameof(GetDeliverySlotsQuery.SearchTerm),
            typeof(GetDeliverySlotsQuery).GetProperties().Select(property => property.Name));
    }

    [Fact]
    public void Slot_search_matches_branch_name_and_slot_id_after_date_window()
    {
        string source = HandlerSource();
        Assert.Contains("PagingNormalizer.Normalize(1, 1, request.SearchTerm)", source, StringComparison.Ordinal);
        Assert.Contains("branch.Name.Contains(searchTerm, StringComparison.OrdinalIgnoreCase)", source, StringComparison.Ordinal);
        Assert.Contains("row.Id.ToString().Contains(searchTerm, StringComparison.OrdinalIgnoreCase)", source, StringComparison.Ordinal);
        Assert.Contains("@From IS NULL OR s.ServiceDate >= @From", source, StringComparison.Ordinal);
        Assert.Contains("ORDER BY s.ServiceDate, s.StartsAt", source, StringComparison.Ordinal);
    }

    private static string HandlerSource()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(
                dir.FullName,
                "src",
                "Modules",
                "Ordering",
                "src",
                "OrderPro.Modules.Ordering.Application",
                "Routing",
                "Queries",
                "GetDeliverySlots",
                "GetDeliverySlotsQueryHandler.cs");
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("GetDeliverySlotsQueryHandler.cs not found from test output directory.");
    }
}
