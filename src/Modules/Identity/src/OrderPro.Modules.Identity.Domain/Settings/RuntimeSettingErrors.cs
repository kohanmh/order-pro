using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.Domain.Settings;

public static class RuntimeSettingErrors
{
    public static readonly Error Invalid = Error.Problem("Settings.Invalid", "The setting key or value is invalid");

    public static readonly Error UnknownKey =
        Error.NotFound("Settings.UnknownKey", "The runtime setting key is not in the allowlist");
}
