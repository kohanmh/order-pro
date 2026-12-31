namespace OrderPro.Modules.Identity.UnitTests.Users;

public sealed class SearchUserIdsSqlTests
{
    [Fact]
    public void User_id_search_matches_list_fullname_mobile_and_id()
    {
        string source = HandlerSource();

        Assert.Contains("PagingNormalizer.Normalize", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(u.[FirstName]) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(u.[LastName]) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(CONCAT(u.[FirstName], N' ', u.[LastName])) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(u.[Mobile]) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(36), u.[Id]) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("SELECT TOP (200)", source, StringComparison.Ordinal);
        Assert.DoesNotContain("u.[Email]", source, StringComparison.Ordinal);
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
                "Identity",
                "src",
                "OrderPro.Modules.Identity.Application",
                "Users",
                "Queries",
                "SearchUserIds",
                "SearchUserIdsQueryHandler.cs");
            if (File.Exists(candidate))
            {
                string repository = Path.Combine(dir.FullName, "src", "Modules", "Identity", "src",
                    "OrderPro.Modules.Identity.Infrastructure", "Users", "Queries", "UserLookupQueryRepository.cs");
                string implementation = File.ReadAllText(repository);
                int start = implementation.IndexOf("public Task<IReadOnlyList<Guid>> SearchIdsAsync", StringComparison.Ordinal);
                Assert.True(start >= 0);
                int end = implementation.IndexOf("    }", start, StringComparison.Ordinal);
                Assert.True(end > start);
                return File.ReadAllText(candidate) + implementation[start..end];
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("SearchUserIdsQueryHandler.cs not found from test output directory.");
    }
}
