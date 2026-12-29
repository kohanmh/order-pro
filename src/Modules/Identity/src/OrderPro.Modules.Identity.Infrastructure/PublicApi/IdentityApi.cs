using System.Globalization;
using MediatR;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Application.Settings.Get;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUserProductCategories;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUsersByIds;
using OrderPro.Modules.Identity.Application.Users.Queries.SearchUserIds;
using OrderPro.Modules.Identity.PublicApi;

namespace OrderPro.Modules.Identity.Infrastructure.PublicApi;

internal sealed class IdentityApi(
    ISender sender,
    IPostalCodeInquiry postalCodeInquiry,
    ILogger<IdentityApi> logger) : IIdentityApi
{
    public async Task<Result<IdentityProductCategoryGrant>> GetUserProductCategoryGrantAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (userId == Guid.Empty)
        {
            return Result.Failure<IdentityProductCategoryGrant>(Error.Unauthorized(
                "Identity.ProductCategoryUserRequired", "A user identity is required."));
        }

        Result<IReadOnlyList<Guid>> result = await sender.Send(
            new GetUserProductCategoriesQuery(userId), cancellationToken);
        if (result.IsFailure)
        {
            logger.LogWarning("Identity product category grant failed: {ErrorCode}", result.Error.Code);
            return Result.Failure<IdentityProductCategoryGrant>(result.Error);
        }

        // Match the existing endpoint: a successful lookup without assignments is unrestricted.
        // An invalid assignment must not turn a restricted response into unrestricted access.
        IReadOnlyList<Guid> assigned = result.Value;
        Guid[] ids = [.. assigned.Where(id => id != Guid.Empty).Distinct()];
        return new IdentityProductCategoryGrant(assigned.Count > 0, ids);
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

    public async Task<IReadOnlyList<Guid>> SearchUserIdsAsync(
        string searchTerm,
        CancellationToken cancellationToken = default)
    {
        Result<IReadOnlyList<Guid>> result = await sender.Send(
            new SearchUserIdsQuery(searchTerm),
            cancellationToken);
        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "IdentityApi SearchUserIdsAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return [];
        }

        return result.Value;
    }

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

    public async Task<Result<IdentityPostalCodeInquiryResult>> InquirePostalCodeAsync(
        string postalCode,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(postalCode))
        {
            return Result.Failure<IdentityPostalCodeInquiryResult>(PostalCodeInquiryErrors.NotFound);
        }

        Result<PostalCodeInquiryResult> result = await postalCodeInquiry.InquireAsync(postalCode.Trim(), cancellationToken);
        if (result.IsFailure)
        {
            return Result.Failure<IdentityPostalCodeInquiryResult>(result.Error);
        }

        PostalCodeInquiryResult row = result.Value;
        return new IdentityPostalCodeInquiryResult(
            row.PostalCode,
            row.Province,
            row.TownShip,
            row.LocalityName,
            row.LocalityType,
            row.SubLocality,
            row.Street,
            row.Street2,
            row.HouseNumber,
            row.Address,
            row.Latitude,
            row.Longitude,
            row.TrackId);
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
