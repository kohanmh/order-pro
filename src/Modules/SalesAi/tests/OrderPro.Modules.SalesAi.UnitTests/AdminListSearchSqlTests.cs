using OrderPro.Modules.SalesAi.Application.Briefings.Queries.GetBriefings;
using OrderPro.Modules.SalesAi.Application.Offers.Queries.ListOfferEvents;
using OrderPro.Modules.SalesAi.Application.Offers.Queries.ListOffers;
using OrderPro.Modules.SalesAi.Application.Opportunities.Queries.GetSalesOpportunities;
using OrderPro.Modules.SalesAi.Application.Visits.Queries.ListVisits;

namespace OrderPro.Modules.SalesAi.UnitTests;

public sealed class AdminListSearchSqlTests
{
    [Fact]
    public void Offers_search_names_kind_status_and_ids_before_paging()
    {
        string source = Source("Offers", "Queries", "ListOffers", "ListOffersQueryHandler.cs");
        Assert.Contains(nameof(ListOffersQuery.SearchTerm), PropertyNames<ListOffersQuery>());
        Assert.Contains("SearchCustomerIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("SearchStoreIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("SearchProductIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("@Search IS NULL", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(o.OfferKind) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(o.Status) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("@HasCustomerMatch = 1 AND o.CustomerId IN @CustomerIds", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {fromSql}", source, StringComparison.Ordinal);
        Assert.Contains("ORDER BY o.CreatedAtUtc DESC, o.Id DESC", source, StringComparison.Ordinal);
        Assert.Contains("OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Offer_events_search_id_offer_and_kind_without_paging()
    {
        string source = Source("Offers", "Queries", "ListOfferEvents", "ListOfferEventsQueryHandler.cs");
        Assert.Contains(nameof(ListOfferEventsQuery.SearchTerm), PropertyNames<ListOfferEventsQuery>());
        Assert.Contains("SELECT TOP (200)", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(36), e.Id) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(36), e.OfferId) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(e.Kind) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("@Search IS NULL", source, StringComparison.Ordinal);
        Assert.Contains("ORDER BY e.OccurredAtUtc DESC, e.Id DESC", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Briefings_search_title_and_visitor_name_before_paging()
    {
        string source = Source("Briefings", "Queries", "GetBriefings", "GetBriefingsQueryHandler.cs");
        Assert.Contains(nameof(GetBriefingsQuery.SearchTerm), PropertyNames<GetBriefingsQuery>());
        Assert.Contains("SearchUserIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(b.Title) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("@HasUserMatch = 1 AND b.VisitorUserId IN @UserIds", source, StringComparison.Ordinal);
        Assert.Contains("@VisitorUserId IS NULL OR b.VisitorUserId = @VisitorUserId", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {fromSql}", source, StringComparison.Ordinal);
        Assert.Contains("ORDER BY b.BriefingDate DESC, b.Id DESC", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Visits_search_status_and_foreign_names_before_paging()
    {
        string source = Source("Visits", "Queries", "ListVisits", "ListVisitsQueryHandler.cs");
        Assert.Contains(nameof(ListVisitsQuery.SearchTerm), PropertyNames<ListVisitsQuery>());
        Assert.Contains("SearchUserIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("SearchCustomerIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("SearchStoreIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(v.Status) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("@HasUserMatch = 1 AND v.VisitorUserId IN @UserIds", source, StringComparison.Ordinal);
        Assert.Contains("@VisitorUserId IS NULL OR v.VisitorUserId = @VisitorUserId", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {fromSql}", source, StringComparison.Ordinal);
        Assert.Contains("ORDER BY v.StartsAtUtc DESC, v.Id DESC", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Opportunities_search_title_type_status_and_names()
    {
        string source = Source("Opportunities", "Queries", "GetSalesOpportunities", "GetSalesOpportunitiesQueryHandler.cs");
        Assert.Contains(nameof(GetSalesOpportunitiesQuery.SearchTerm), PropertyNames<GetSalesOpportunitiesQuery>());
        Assert.Contains("LOWER(o.Title) LIKE '%' + LOWER(@Search) + '%'", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(o.OpportunityType) LIKE '%' + LOWER(@Search) + '%'", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(o.Status) LIKE '%' + LOWER(@Search) + '%'", source, StringComparison.Ordinal);
        Assert.Contains("SearchCustomerIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("SearchStoreIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("SearchProductIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("@HasTypeMatch = 1 AND o.OpportunityType IN @Types", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {fromSql}", source, StringComparison.Ordinal);
        Assert.Contains("ORDER BY o.DetectedAtUtc DESC, o.Id", source, StringComparison.Ordinal);
    }

    private static IEnumerable<string> PropertyNames<T>() =>
        typeof(T).GetProperties().Select(property => property.Name);

    private static string Source(params string[] relativeParts)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(
                [dir.FullName, "src", "Modules", "SalesAi", "src", "OrderPro.Modules.SalesAi.Application", .. relativeParts]);
            if (File.Exists(candidate))
            {
                string repository = Path.Combine(dir.FullName, "src", "Modules", "SalesAi", "src",
                    "OrderPro.Modules.SalesAi.Infrastructure", relativeParts[0], "Queries",
                    relativeParts[^1].Replace("QueryHandler.cs", "QueryRepository.cs", StringComparison.Ordinal));
                Assert.True(File.Exists(repository), repository);
                return File.ReadAllText(candidate) + File.ReadAllText(repository);
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException($"{relativeParts[^1]} not found from test output directory.");
    }
}
