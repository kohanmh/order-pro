using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Identity.Application.Settings.Get;

public sealed record ListAdminRuntimeSettingsQuery : IQuery<IReadOnlyList<RuntimeSettingItemResponse>>;
