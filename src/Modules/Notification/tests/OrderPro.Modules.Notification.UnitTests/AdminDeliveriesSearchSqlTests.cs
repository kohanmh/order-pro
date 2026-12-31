using OrderPro.Modules.Notification.Application.Deliveries.Queries.GetAdminDeliveries;

namespace OrderPro.Modules.Notification.UnitTests;

public sealed class AdminDeliveriesSearchSqlTests
{
    [Fact]
    public void Deliveries_search_keeps_filters_and_matches_displayed_text()
    {
        string source = Source("Deliveries", "Queries", "GetAdminDeliveries", "GetAdminDeliveriesQueryHandler.cs");
        Assert.Contains(nameof(GetAdminDeliveriesQuery.SearchTerm), PropertyNames<GetAdminDeliveriesQuery>());
        Assert.Contains("@Channel IS NULL OR d.Channel = @Channel", source, StringComparison.Ordinal);
        Assert.Contains("@Status IS NULL OR d.Status = @Status", source, StringComparison.Ordinal);
        Assert.Contains("@CorrelationId IS NULL OR d.CorrelationId = @CorrelationId", source, StringComparison.Ordinal);
        Assert.Contains("@FromUtc IS NULL OR d.CreatedAtUtc >= @FromUtc", source, StringComparison.Ordinal);
        Assert.Contains("@ToUtc IS NULL OR d.CreatedAtUtc <= @ToUtc", source, StringComparison.Ordinal);
        Assert.Contains("SearchUserIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(d.Channel) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(d.Status) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(ISNULL(d.CorrelationId, N'')) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(ISNULL(d.Destination, N'')) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(1) {Filters}", source, StringComparison.Ordinal);
        Assert.Contains("ORDER BY d.CreatedAtUtc DESC, d.Id DESC", source, StringComparison.Ordinal);
    }

    private static IEnumerable<string> PropertyNames<T>() =>
        typeof(T).GetProperties().Select(property => property.Name);

    private static string Source(params string[] relativeParts)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(
                [dir.FullName, "src", "Modules", "Notification", "src", "OrderPro.Modules.Notification.Application", .. relativeParts]);
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate) + File.ReadAllText(Path.Combine(dir.FullName, "src", "Modules", "Notification", "src", "OrderPro.Modules.Notification.Infrastructure", "Deliveries", "Queries", "DeliveryAdminQueryRepository.cs"));
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException($"{relativeParts[^1]} not found from test output directory.");
    }
}
