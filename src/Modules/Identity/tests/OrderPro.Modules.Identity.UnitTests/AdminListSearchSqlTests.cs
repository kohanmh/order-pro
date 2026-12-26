using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Identity.Application.Devices;
using OrderPro.Modules.Identity.Application.Devices.Queries.GetAdminDevices;
using OrderPro.Modules.Identity.Application.Otps.Queries.GetAdminOtpCodes;
using OrderPro.Modules.Identity.Application.PushSubscriptions.Queries.GetAdminPushSubscriptions;
using OrderPro.Modules.Identity.Application.Roles.Queries.List;
using OrderPro.Modules.Identity.Application.Session.Queries.GetAdminSessions;
using OrderPro.Modules.Identity.Application.Settings.Get;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUsers;

namespace OrderPro.Modules.Identity.UnitTests;

public sealed class AdminListSearchSqlTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Null_empty_and_whitespace_search_normalize_to_no_filter(string? searchTerm)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 10, searchTerm);
        Assert.Equal(string.Empty, term);
    }

    [Fact]
    public void Identity_admin_lists_expose_SearchTerm()
    {
        Assert.Contains(nameof(GetUsersQuery.SearchTerm), PropertyNames<GetUsersQuery>());
        Assert.Contains(nameof(GetRolesQuery.SearchTerm), PropertyNames<GetRolesQuery>());
        Assert.Contains(nameof(GetAdminOtpCodesQuery.SearchTerm), PropertyNames<GetAdminOtpCodesQuery>());
        Assert.Contains(nameof(GetAdminPushSubscriptionsQuery.SearchTerm), PropertyNames<GetAdminPushSubscriptionsQuery>());
        Assert.Contains(nameof(GetAdminDevicesQuery.SearchTerm), PropertyNames<GetAdminDevicesQuery>());
        Assert.Contains(nameof(GetAdminSessionsQuery.SearchTerm), PropertyNames<GetAdminSessionsQuery>());
        Assert.Contains(nameof(ListAdminRuntimeSettingsQuery.SearchTerm), PropertyNames<ListAdminRuntimeSettingsQuery>());
    }

    [Fact]
    public void Users_search_includes_email_and_full_name()
    {
        string source = Source("Users", "Queries", "GetUsers", "GetUsersQueryHandler.cs");
        Assert.Contains("LOWER(ISNULL(u.Email, ''))", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(u.Username)", source, StringComparison.Ordinal);
        Assert.Contains("ISNULL(u.FirstName, '') + N' ' + ISNULL(u.LastName, '')", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {baseSql}", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Roles_search_normalizes_and_matches_application_labels()
    {
        string source = Source("Roles", "Queries", "List", "GetRolesQueryHandler.cs");
        Assert.Contains("PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm)", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(r.Name) LIKE '%' + LOWER(@Search) + '%'", source, StringComparison.Ordinal);
        Assert.Contains("N'ادمین'", source, StringComparison.Ordinal);
        Assert.Contains("N'مشتری'", source, StringComparison.Ordinal);
        Assert.Contains("Search = term", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(DISTINCT r.Id) {baseSql}", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Otp_codes_search_includes_id_and_displayed_fields()
    {
        string source = Source("Otps", "Queries", "GetAdminOtpCodes", "GetAdminOtpCodesQueryHandler.cs");
        Assert.Contains("LOWER(o.Mobile)", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(36), o.Id)", source, StringComparison.Ordinal);
        Assert.Contains("o.CreatedAtUtc", source, StringComparison.Ordinal);
        Assert.Contains("o.ExpiresAtUtc", source, StringComparison.Ordinal);
        Assert.Contains("o.IsUsed", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {baseSql}", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Push_subscriptions_search_includes_endpoint_ids_and_user_names()
    {
        string source = Source(
            "PushSubscriptions",
            "Queries",
            "GetAdminPushSubscriptions",
            "GetAdminPushSubscriptionsQuery.cs");
        Assert.Contains("p.Endpoint", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(36), p.Id)", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(36), p.UserId)", source, StringComparison.Ordinal);
        Assert.Contains("ISNULL(u.FirstName, '') + N' ' + ISNULL(u.LastName, '')", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {baseSql}", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Devices_and_sessions_search_raw_and_displayed_device_names()
    {
        string devices = Source("Devices", "Queries", "GetAdminDevices", "GetAdminDevicesQueryHandler.cs");
        Assert.Contains("DeviceDisplayName.DeviceListSearchSql", devices, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(36), d.Id)", devices, StringComparison.Ordinal);
        Assert.Contains("@UserId IS NULL OR d.UserId = @UserId", devices, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {baseSql}", devices, StringComparison.Ordinal);

        string sessions = Source("Session", "Queries", "GetAdminSessions", "GetAdminSessionsQueryHandler.cs");
        Assert.Contains("DeviceDisplayName.SessionListSearchSql", sessions, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(36), s.Id)", sessions, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {baseSql}", sessions, StringComparison.Ordinal);

        Assert.Contains("macOS", DeviceDisplayName.DeviceListSearchSql, StringComparison.Ordinal);
        Assert.Contains("Windows", DeviceDisplayName.DeviceListSearchSql, StringComparison.Ordinal);
        Assert.Contains("LOWER(ISNULL(d.DeviceName, N''))", DeviceDisplayName.DeviceListSearchSql, StringComparison.Ordinal);
        Assert.Contains("macOS", DeviceDisplayName.SessionListSearchSql, StringComparison.Ordinal);
    }

    [Fact]
    public void Runtime_settings_search_filters_catalog_fields_in_memory()
    {
        string source = Source("Settings", "GET", "ListAdminRuntimeSettingsQueryHandler.cs");
        Assert.Contains("PagingNormalizer.Normalize(1, 1, request.SearchTerm)", source, StringComparison.Ordinal);
        Assert.Contains("row.Key.Contains(term, StringComparison.OrdinalIgnoreCase)", source, StringComparison.Ordinal);
        Assert.Contains("row.Group.Contains(term, StringComparison.OrdinalIgnoreCase)", source, StringComparison.Ordinal);
        Assert.Contains("row.Help.Contains(term, StringComparison.OrdinalIgnoreCase)", source, StringComparison.Ordinal);
        Assert.Contains("row.Kind.Contains(term, StringComparison.OrdinalIgnoreCase)", source, StringComparison.Ordinal);
        Assert.Contains("term.Length == 0", source, StringComparison.Ordinal);
    }

    private static IEnumerable<string> PropertyNames<T>() =>
        typeof(T).GetProperties().Select(property => property.Name);

    private static string Source(params string[] relativeParts)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(
                [dir.FullName, "src", "Modules", "Identity", "src", "OrderPro.Modules.Identity.Application", .. relativeParts]);
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException($"{relativeParts[^1]} not found from test output directory.");
    }
}
