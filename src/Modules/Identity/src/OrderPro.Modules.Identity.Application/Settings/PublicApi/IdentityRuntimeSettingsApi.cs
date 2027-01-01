using OrderPro.BuildingBlocks.Application.Composition;
using System.Globalization;
using MediatR;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Application.Settings.Get;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUserProductCategories;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUsersByIds;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUser;
using OrderPro.Modules.Identity.Application.Users.Queries.SearchUserIds;
using OrderPro.Modules.Identity.PublicApi;

namespace OrderPro.Modules.Identity.Application.Settings.PublicApi;

[ModulePublicApi(typeof(IIdentityRuntimeSettingsApi))]
internal sealed class IdentityRuntimeSettingsApi(ISender sender, ILogger<IdentityRuntimeSettingsApi> logger) : IIdentityRuntimeSettingsApi
{
    public async Task<bool> GetBoolRuntimeSettingAsync(
        string key,
        bool fallback,
        CancellationToken cancellationToken = default)
    {
        string? raw = await ReadRuntimeSettingAsync(key, "GetBoolRuntimeSettingAsync", cancellationToken);
        if (raw is null)
        {
            return fallback;
        }

        if (raw.Equals("true", StringComparison.OrdinalIgnoreCase) || raw == "1")
        {
            return true;
        }

        if (raw.Equals("false", StringComparison.OrdinalIgnoreCase) || raw == "0")
        {
            return false;
        }

        return fallback;
    }

    public async Task<int> GetIntRuntimeSettingAsync(
        string key,
        int fallback,
        CancellationToken cancellationToken = default)
    {
        string? raw = await ReadRuntimeSettingAsync(key, "GetIntRuntimeSettingAsync", cancellationToken);
        if (raw is null)
        {
            return fallback;
        }

        return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number)
            ? number
            : fallback;
    }

    public async Task<string> GetStringRuntimeSettingAsync(
        string key,
        string fallback,
        CancellationToken cancellationToken = default)
    {
        string? raw = await ReadRuntimeSettingAsync(key, "GetStringRuntimeSettingAsync", cancellationToken);
        return string.IsNullOrWhiteSpace(raw) ? fallback : raw.Trim();
    }

    private async Task<string?> ReadRuntimeSettingAsync(
        string key,
        string operation,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return null;
        }

        string trimmed = key.Trim();
        Result<IReadOnlyDictionary<string, string>> result = await sender.Send(
            new GetRuntimeSettingValuesQuery([trimmed]),
            cancellationToken);

        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "IdentityApi {Operation} failed: {ErrorCode} - {ErrorMessage}",
                    operation,
                    result.Error.Code,
                    result.Error.Description);
            }

            return null;
        }

        return result.Value.TryGetValue(trimmed, out string? raw) && !string.IsNullOrWhiteSpace(raw)
            ? raw
            : null;
    }
}
