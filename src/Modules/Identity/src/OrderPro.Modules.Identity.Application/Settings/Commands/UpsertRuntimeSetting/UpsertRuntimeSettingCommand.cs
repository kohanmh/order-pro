namespace OrderPro.Modules.Identity.Application.Settings.Set;

public sealed record UpsertRuntimeSettingCommand(
    string Key,
    string? Value,
    Guid? UpdatedBy) : ICommand<Guid>;