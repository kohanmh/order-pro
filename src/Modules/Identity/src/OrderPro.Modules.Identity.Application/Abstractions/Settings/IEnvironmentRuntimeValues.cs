namespace OrderPro.Modules.Identity.Application.Abstractions.Settings;

public interface IEnvironmentRuntimeValues
{
    string? GetRaw(string key);
}
