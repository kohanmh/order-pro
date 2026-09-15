using System.Data.Common;
using Dapper;

namespace OrderPro.Modules.Catalog.Application.Homepage.Queries.GetAdminHomepageSections;

internal sealed record SectionRow(
    Guid Id,
    string Title,
    string DisplayType,
    int MaxProducts,
    Guid? CategoryId,
    int SortOrder,
    bool IsActive,
    DateTime? StartsAtUtc,
    DateTime? EndsAtUtc,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    byte[] RowVersion);

internal static class HomepageSectionAdminMapper
{
    public static async Task<List<HomepageSectionAdminResponse>> MapAsync(
        DbConnection connection,
        IReadOnlyList<SectionRow> rows)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        Guid[] ids = [.. rows.Select(x => x.Id)];
        const string productSql =
            """
            SELECT SectionId, ProductId, SortOrder
            FROM [catalog].HomepageSectionProducts
            WHERE SectionId IN @Ids
            ORDER BY SortOrder ASC
            """;
        List<ProductLink> products =
            (await connection.QueryAsync<ProductLink>(productSql, new { Ids = ids })).AsList();

        const string audienceSql =
            """
            SELECT SectionId, Kind, AudienceId
            FROM [catalog].HomepageAudienceRestrictions
            WHERE SectionId IN @Ids
            """;
        List<AudienceLink> audiences =
            (await connection.QueryAsync<AudienceLink>(audienceSql, new { Ids = ids })).AsList();

        return rows.Select(x => new HomepageSectionAdminResponse(
            x.Id,
            x.Title,
            x.DisplayType,
            x.MaxProducts,
            x.CategoryId,
            x.SortOrder,
            x.IsActive,
            x.StartsAtUtc,
            x.EndsAtUtc,
            products.Where(p => p.SectionId == x.Id).Select(p => p.ProductId).ToArray(),
            AudienceIds(audiences, x.Id, "Customer"),
            AudienceIds(audiences, x.Id, "CustomerCategory"),
            AudienceIds(audiences, x.Id, "StoreCategory"),
            x.CreatedAtUtc,
            x.UpdatedAtUtc,
            Convert.ToBase64String(x.RowVersion))).ToList();
    }

    private static Guid[] AudienceIds(IReadOnlyList<AudienceLink> rows, Guid sectionId, string kind) =>
        [.. rows.Where(x => x.SectionId == sectionId && x.Kind == kind).Select(x => x.AudienceId)];

    private sealed record ProductLink(Guid SectionId, Guid ProductId, int SortOrder);

    private sealed record AudienceLink(Guid SectionId, string Kind, Guid AudienceId);
}
