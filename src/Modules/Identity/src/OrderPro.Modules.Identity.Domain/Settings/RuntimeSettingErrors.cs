using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.Domain.Settings;

public static class RuntimeSettingErrors
{
    public static readonly Error Invalid = Error.Problem("Settings.Invalid", "The setting key or value is invalid");
}
