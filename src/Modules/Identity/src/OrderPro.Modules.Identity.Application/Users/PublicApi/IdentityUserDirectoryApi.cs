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

namespace OrderPro.Modules.Identity.Application.Users.PublicApi;

[ModulePublicApi(typeof(IIdentityUserDirectoryApi))]
internal sealed class IdentityUserDirectoryApi(ISender sender, ILogger<IdentityUserDirectoryApi> logger) : IIdentityUserDirectoryApi
{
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

    public async Task<IdentityUserDetails?> GetUserDetailsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        Result<UserResponse> result = await sender.Send(new GetUserQuery(userId), cancellationToken);
        if (result.IsFailure)
        {
            return null;
        }
        UserResponse row = result.Value;
        return new(row.Id, row.FirstName ?? string.Empty, row.LastName ?? string.Empty,
            row.Mobile ?? string.Empty, row.Username ?? string.Empty, row.Email ?? string.Empty, row.Status ?? string.Empty);
    }

}
