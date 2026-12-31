using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.Identity.Application.Settings.Queries;

internal interface IRuntimeSettingQueryRepository : IQueryRepository
{
    Task<IReadOnlyList<RuntimeSettingReadRow>> ListAsync(CancellationToken cancellationToken);
}

internal sealed record RuntimeSettingReadRow(string Key, string Value, Guid? UpdatedBy, DateTime UpdatedAtUtc);
