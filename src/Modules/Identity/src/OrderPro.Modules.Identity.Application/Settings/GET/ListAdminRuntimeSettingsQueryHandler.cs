using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Identity.Application.Abstractions.Settings;

namespace OrderPro.Modules.Identity.Application.Settings.Get;

internal sealed class ListAdminRuntimeSettingsQueryHandler(IRuntimeSettingReader reader)
    : IQueryHandler<ListAdminRuntimeSettingsQuery, IReadOnlyList<RuntimeSettingItemResponse>>
{
    public async Task<Result<IReadOnlyList<RuntimeSettingItemResponse>>> Handle(
        ListAdminRuntimeSettingsQuery request,
        CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        IReadOnlyList<RuntimeSettingSnapshot> rows = await reader.DescribeAllAsync(cancellationToken);
        IEnumerable<RuntimeSettingSnapshot> filtered = term.Length == 0
            ? rows
            : rows.Where(row =>
                row.Key.Contains(term, StringComparison.OrdinalIgnoreCase)
                || row.Group.Contains(term, StringComparison.OrdinalIgnoreCase)
                || row.Help.Contains(term, StringComparison.OrdinalIgnoreCase)
                || row.Kind.Contains(term, StringComparison.OrdinalIgnoreCase));

        return filtered.Select(row => new RuntimeSettingItemResponse(
            row.Key,
            row.Group,
            row.Help,
            row.Kind,
            row.Accepts,
            row.Minimum,
            row.Default,
            row.Effective,
            row.Overridden,
            row.UpdatedBy,
            row.UpdatedAtUtc)).ToList();
    }
}
