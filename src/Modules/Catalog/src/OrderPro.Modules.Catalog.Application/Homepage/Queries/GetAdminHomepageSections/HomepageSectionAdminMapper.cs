using System.Data.Common;
using Dapper;

namespace OrderPro.Modules.Catalog.Application.Homepage.Queries.GetAdminHomepageSections;

internal sealed record SectionRow(
    Guid Id,
    string Title,
    string DisplayType,
    int MaxProducts,
    bool IsActive,
    DateTime? StartsAtUtc,
    DateTime? EndsAtUtc,
    byte[] RowVersion);

internal static class HomepageSectionAdminMapper
{
    public static async Task<List<HomepageSectionAdminResponse>> MapAsync(IReadOnlyList<SectionRow> rows)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        return rows.Select(x => new HomepageSectionAdminResponse(
            x.Id,
            x.Title,
            x.DisplayType,
            x.MaxProducts,
            x.IsActive,
            x.StartsAtUtc,
            x.EndsAtUtc,
            Convert.ToBase64String(x.RowVersion))).ToList();
    }

    private sealed record ProductLink(Guid SectionId, Guid ProductId, int SortOrder);

    private sealed record AudienceLink(Guid SectionId, string Kind, Guid AudienceId);
}
