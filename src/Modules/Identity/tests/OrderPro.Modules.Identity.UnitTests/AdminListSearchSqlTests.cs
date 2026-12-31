using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Identity.Application.Devices;
using OrderPro.Modules.Identity.Application.Devices.Queries.GetAdminDevices;
using OrderPro.Modules.Identity.Application.Otps.Queries.GetAdminOtpCodes;
using OrderPro.Modules.Identity.Application.PushSubscriptions.Queries.GetAdminPushSubscriptions;
using OrderPro.Modules.Identity.Application.Roles.Queries.GetRoleUsers;
using OrderPro.Modules.Identity.Application.Roles.Queries.All;
using OrderPro.Modules.Identity.Application.Roles.Queries.List;
using OrderPro.Modules.Identity.Application.Session.Queries.GetAdminSessions;
using OrderPro.Modules.Identity.Application.Settings.Get;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUsers;
using OrderPro.Modules.Identity.Application.Devices.Queries.ListMobileDevices;
using OrderPro.Modules.Identity.Application.Devices.Queries.ListUserDevices;
using OrderPro.Modules.Identity.Application.Permissions.Queries.All;
using OrderPro.Modules.Identity.Application.Roles.Queries.GetApplications;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUserProductCategories;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUserRoles;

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
        Assert.Contains(nameof(GetRoleUserQuery.SearchTerm), PropertyNames<GetRoleUserQuery>());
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
        Assert.Contains("N'فعال'", source, StringComparison.Ordinal);
        Assert.Contains("N'غیر فعال'", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Role_users_search_keeps_role_scope_and_shared_count()
    {
        string source = Source("Roles", "Queries", "GetRoleUsers", "GetRoleUsersQueryHandler.cs");
        Assert.Contains("PagingNormalizer.Normalize", source, StringComparison.Ordinal);
        Assert.Contains("ur.[RoleId] = @RoleId", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(u.FirstName) LIKE '%' + LOWER(@Search) + '%'", source, StringComparison.Ordinal);
        Assert.Contains("N'فعال'", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {fromAndWhere}", source, StringComparison.Ordinal);
        Assert.Contains("OFFSET @Offset ROWS", source, StringComparison.Ordinal);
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
        Assert.Contains("DeviceDisplayNameSql.DeviceListSearchSql", devices, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(36), d.Id)", devices, StringComparison.Ordinal);
        Assert.Contains("@UserId IS NULL OR d.UserId = @UserId", devices, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {baseSql}", devices, StringComparison.Ordinal);

        string sessions = Source("Sessions", "Queries", "GetAdminSessions", "GetAdminSessionsQueryHandler.cs");
        Assert.Contains("DeviceDisplayNameSql.SessionListSearchSql", sessions, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(36), s.Id)", sessions, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {baseSql}", sessions, StringComparison.Ordinal);

        string displaySql = InfrastructureSource("Devices", "Queries", "DeviceDisplayNameSql.cs");
        int sessionOffset = displaySql.IndexOf("public const string SessionListSearchSql", StringComparison.Ordinal);
        Assert.True(sessionOffset > 0);
        string deviceSql = displaySql[..sessionOffset];
        string sessionSql = displaySql[sessionOffset..];
        Assert.Contains("macOS", deviceSql, StringComparison.Ordinal);
        Assert.Contains("Windows", deviceSql, StringComparison.Ordinal);
        Assert.Contains("LOWER(ISNULL(d.DeviceName, N''))", deviceSql, StringComparison.Ordinal);
        Assert.Contains("macOS", sessionSql, StringComparison.Ordinal);
    }

    [Fact]
    public void Runtime_settings_search_filters_catalog_fields_in_memory()
    {
        string source = Source("Settings", "Queries", "ListAdminRuntimeSettings", "ListAdminRuntimeSettingsQueryHandler.cs");
        Assert.Contains("PagingNormalizer.Normalize(1, 1, request.SearchTerm)", source, StringComparison.Ordinal);
        Assert.Contains("row.Key.Contains(term, StringComparison.OrdinalIgnoreCase)", source, StringComparison.Ordinal);
        Assert.Contains("row.Group.Contains(term, StringComparison.OrdinalIgnoreCase)", source, StringComparison.Ordinal);
        Assert.Contains("row.Help.Contains(term, StringComparison.OrdinalIgnoreCase)", source, StringComparison.Ordinal);
        Assert.Contains("row.Kind.Contains(term, StringComparison.OrdinalIgnoreCase)", source, StringComparison.Ordinal);
        Assert.Contains("term.Length == 0", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Active_role_lookup_searches_name_and_keeps_active_filter()
    {
        string source = Source("Roles", "Queries", "All", "GetAllRolesQueryHandler.cs");
        Assert.Contains(nameof(GetAllRolesQuery.SearchTerm), PropertyNames<GetAllRolesQuery>());
        Assert.Contains("WHERE IsActive = 1", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(Name) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("@Search IS NULL", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Portal_identity_lists_search_displayed_fields_without_changing_empty_results()
    {
        Assert.Contains(nameof(ListMobileDevicesQuery.SearchTerm), PropertyNames<ListMobileDevicesQuery>());
        Assert.Contains(nameof(ListUserDevicesQuery.SearchTerm), PropertyNames<ListUserDevicesQuery>());
        Assert.Contains(nameof(GetApplicationsQuery.SearchTerm), PropertyNames<GetApplicationsQuery>());
        Assert.Contains(nameof(GetUserRolesQuery.SearchTerm), PropertyNames<GetUserRolesQuery>());
        Assert.Contains(nameof(GetPermissionsGroupedQuery.SearchTerm), PropertyNames<GetPermissionsGroupedQuery>());
        Assert.Contains(nameof(GetUserProductCategoryDetailsQuery.SearchTerm), PropertyNames<GetUserProductCategoryDetailsQuery>());
        Assert.Contains(nameof(GetAdminPushSubscriptionsQuery.SearchTerm), PropertyNames<GetAdminPushSubscriptionsQuery>());

        string mobileDevices = Source("Devices", "Queries", "ListMobileDevices", "ListMobileDevicesQueryHandler.cs");
        string userDevices = Source("Devices", "Queries", "ListUserDevices", "ListUserDevicesQueryHandler.cs");
        string applications = Source("Roles", "Queries", "GetApplications", "GetApplicationsQueryHandler.cs");
        string userRoles = Source("Users", "Queries", "GetUserRoles", "GetUserRolesQueryHandler.cs");
        string permissions = Source("Permissions", "Queries", "All", "GetPermissionsGroupedQueryHandler.cs");
        string categories = Source("Users", "Queries", "GetUserProductCategories", "GetUserProductCategoryDetailsQueryHandler.cs");
        string push = Source("PushSubscriptions", "Queries", "GetAdminPushSubscriptions", "GetAdminPushSubscriptionsQuery.cs");

        Assert.Contains("int active = rows.Count(item => item.IsActive)", mobileDevices, StringComparison.Ordinal);
        Assert.Contains("فعال", mobileDevices, StringComparison.Ordinal);
        Assert.Contains("item.DeviceName?.Contains(term", mobileDevices, StringComparison.Ordinal);
        Assert.Contains("item.Platform.Contains(term", mobileDevices, StringComparison.Ordinal);
        Assert.Contains("item.DeviceName?.Contains(term", userDevices, StringComparison.Ordinal);
        Assert.Contains("item.DisplayName.Contains(term", applications, StringComparison.Ordinal);
        Assert.Contains("ur.UserId = @UserId", userRoles, StringComparison.Ordinal);
        Assert.Contains("N'فعال' LIKE N'%' + @Search + N'%'", userRoles, StringComparison.Ordinal);
        Assert.Contains("item.DisplayNameFa.Contains(term", permissions, StringComparison.Ordinal);
        Assert.Contains("item.Name.Contains(term", categories, StringComparison.Ordinal);
        Assert.Contains("item.Parent?.Name.Contains(term", categories, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {baseSql}", push, StringComparison.Ordinal);
        Assert.Contains("OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY", push, StringComparison.Ordinal);
        Assert.Contains("LOWER(ISNULL(p.Endpoint, ''))", push, StringComparison.Ordinal);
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
                string application = File.ReadAllText(candidate);
                string? repository = relativeParts[^1] switch
                {
                    "GetUsersQueryHandler.cs" or "GetUserRolesQueryHandler.cs" => "Users/Queries/UserLookupQueryRepository.cs",
                    "GetRoleUsersQueryHandler.cs" or "GetRolesQueryHandler.cs" or "GetAllRolesQueryHandler.cs" => "Roles/Queries/RoleLookupQueryRepository.cs",
                    "GetAdminOtpCodesQueryHandler.cs" => "Otps/Queries/OtpAdminQueryRepository.cs",
                    "GetAdminPushSubscriptionsQuery.cs" => "PushSubscriptions/Queries/PushSubscriptionAdminQueryRepository.cs",
                    "GetAdminDevicesQueryHandler.cs" => "Devices/Queries/DeviceAdminQueryRepository.cs",
                    "GetAdminSessionsQueryHandler.cs" => "Sessions/Queries/SessionAdminQueryRepository.cs",
                    _ => null
                };
                return repository is null ? application : application + InfrastructureSource(repository.Split('/'));
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException($"{relativeParts[^1]} not found from test output directory.");
    }

    private static string InfrastructureSource(params string[] relativeParts)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(
                [dir.FullName, "src", "Modules", "Identity", "src", "OrderPro.Modules.Identity.Infrastructure", .. relativeParts]);
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }
            dir = dir.Parent;
        }
        throw new InvalidOperationException($"{relativeParts[^1]} not found from test output directory.");
    }
}
