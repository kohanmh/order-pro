using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Settings;
using OrderPro.Modules.Identity.Application.Settings;

namespace OrderPro.Modules.Identity.Application.Settings.Get;

public sealed record GetRuntimeSettingValuesQuery(IReadOnlyList<string> Keys)
    : IQuery<IReadOnlyDictionary<string, string>>;

internal sealed class GetRuntimeSettingValuesQueryHandler(IRuntimeSettingReader reader)
    : IQueryHandler<GetRuntimeSettingValuesQuery, IReadOnlyDictionary<string, string>>
{
    public async Task<Result<IReadOnlyDictionary<string, string>>> Handle(
        GetRuntimeSettingValuesQuery request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<RuntimeSettingSnapshot> rows = await reader.DescribeAllAsync(cancellationToken);
        var wanted = new HashSet<string>(
            (request.Keys ?? []).Where(item => !string.IsNullOrWhiteSpace(item)).Select(item => item.Trim()),
            StringComparer.Ordinal);
        Dictionary<string, string> map = [];
        foreach (RuntimeSettingSnapshot row in rows)
        {
            if ((wanted.Count == 0 || wanted.Contains(row.Key)) && row.Effective is not null)
            {
                map[row.Key] = RuntimeSettingCatalog.Format(row.Effective);
            }
        }

        return map;
    }
}
