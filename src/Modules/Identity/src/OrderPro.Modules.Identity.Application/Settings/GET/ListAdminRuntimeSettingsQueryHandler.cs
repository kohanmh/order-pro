using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Settings;

namespace OrderPro.Modules.Identity.Application.Settings.Get;

internal sealed class ListAdminRuntimeSettingsQueryHandler(IRuntimeSettingReader reader)
    : IQueryHandler<ListAdminRuntimeSettingsQuery, IReadOnlyList<RuntimeSettingItemResponse>>
{
    public async Task<Result<IReadOnlyList<RuntimeSettingItemResponse>>> Handle(
        ListAdminRuntimeSettingsQuery request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<RuntimeSettingSnapshot> rows = await reader.DescribeAllAsync(cancellationToken);
        return rows.Select(row => new RuntimeSettingItemResponse(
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
