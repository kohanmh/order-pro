using MediatR;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Settings.Get;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUserProductCategories;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUsersByIds;
using OrderPro.Modules.Identity.PublicApi;

namespace OrderPro.Modules.Identity.Infrastructure.PublicApi;

internal sealed class IdentityApi(ISender sender, ILogger<IdentityApi> logger) : IIdentityApi
{
    public async Task<IdentityProductCategoryGrant> GetUserProductCategoryGrantAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            return new IdentityProductCategoryGrant(false, []);
        }

        Result<IReadOnlyList<Guid>> result = await sender.Send(
            new GetUserProductCategoriesQuery(userId),
            cancellationToken);
        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "IdentityApi GetUserProductCategoryGrantAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            // Match internal HTTP contract: failure means restricted with no roots.
            return new IdentityProductCategoryGrant(true, []);
        }

        Guid[] ids = [.. result.Value.Where(id => id != Guid.Empty).Distinct()];
        return new IdentityProductCategoryGrant(ids.Length > 0, ids);
    }

    public async Task<IReadOnlyDictionary<Guid, IdentityUserLookup>> GetUsersByIdsAsync(
        IReadOnlyList<Guid> userIds,
        CancellationToken cancellationToken = default)
    {
        Guid[] ids = [.. userIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0)
        {
            return new Dictionary<Guid, IdentityUserLookup>();
        }

        Result<IReadOnlyList<UserLookupResponse>> result = await sender.Send(
            new GetUsersByIdsQuery(ids),
            cancellationToken);
        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "IdentityApi GetUsersByIdsAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return new Dictionary<Guid, IdentityUserLookup>();
        }

        return result.Value
            .Where(item => item.Id != Guid.Empty)
            .GroupBy(item => item.Id)
            .ToDictionary(
                group => group.Key,
                group =>
                {
                    UserLookupResponse item = group.First();
                    return new IdentityUserLookup(
                        item.Id,
                        item.FirstName ?? string.Empty,
                        item.LastName ?? string.Empty,
                        item.Mobile ?? string.Empty);
                });
    }

    public async Task<bool> GetBoolRuntimeSettingAsync(
        string key,
        bool fallback,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return fallback;
        }

        Result<IReadOnlyDictionary<string, string>> result = await sender.Send(
            new GetRuntimeSettingValuesQuery([key.Trim()]),
            cancellationToken);

        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "IdentityApi GetBoolRuntimeSettingAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return fallback;
        }

        if (!result.Value.TryGetValue(key.Trim(), out string? raw) || string.IsNullOrWhiteSpace(raw))
        {
            return fallback;
        }

        return raw.Equals("true", StringComparison.OrdinalIgnoreCase) || raw == "1";
    }
}
