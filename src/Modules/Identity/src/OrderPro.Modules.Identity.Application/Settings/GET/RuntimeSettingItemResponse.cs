namespace OrderPro.Modules.Identity.Application.Settings.Get;

public sealed record RuntimeSettingItemResponse(
    string Key,
    string Group,
    string Help,
    string Kind,
    string Accepts,
    int? Minimum,
    object? Default,
    object? Effective,
    bool Overridden,
    Guid? UpdatedBy,
    DateTime? UpdatedAtUtc);
