namespace OrderPro.Modules.Identity.Application.Settings.Get;

public sealed record ListAdminRuntimeSettingsQuery(string SearchTerm = "")
    : IQuery<IReadOnlyList<RuntimeSettingItemResponse>>;
