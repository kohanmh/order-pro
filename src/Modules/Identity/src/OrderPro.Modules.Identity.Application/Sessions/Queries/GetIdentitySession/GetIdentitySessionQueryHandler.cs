using OrderPro.Modules.Identity.Application.Settings.Queries;
using OrderPro.Modules.Identity.Application.Session.Queries;
using OrderPro.Modules.Identity.Domain.RuntimeSettings;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUser;

namespace OrderPro.Modules.Identity.Application.Session.Queries.GetIdentitySession;

internal sealed class GetIdentitySessionQueryHandler(
    ISessionAdminQueryRepository queries,
    IRuntimeSettingQueryRepository settings)
    : IQueryHandler<GetIdentitySessionQuery, IdentitySessionResponse>
{
    public async Task<Result<IdentitySessionResponse>> Handle(
        GetIdentitySessionQuery request,
        CancellationToken cancellationToken)
    {


        UserResponse? user = await queries.GetSessionUserAsync(request.UserId, cancellationToken);
        if (user is null)
        {
            return Result.Failure<IdentitySessionResponse>(UserErrors.NotFound(request.UserId));
        }

        (Guid? customerId, Guid? storeId) = await ReadBusinessContextAsync(
            request.UserId,
            request.ExternalSessionId,
            cancellationToken);

        IReadOnlyList<RuntimeSettingReadRow> rows = await settings.ListAsync(cancellationToken);
        IReadOnlyDictionary<string, string> map = rows
            .GroupBy(item => item.Key, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Last().Value, StringComparer.Ordinal);

        string[] permissions = request.Permissions
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(item => item, StringComparer.Ordinal)
            .ToArray();

        return new IdentitySessionResponse(user, permissions, map, customerId, storeId);
    }

    private async Task<(Guid? CustomerId, Guid? StoreId)> ReadBusinessContextAsync(
        Guid userId,
        string? externalSessionId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(externalSessionId))
        {
            return (null, null);
        }



        BusinessContextRow? row = await queries.GetBusinessContextAsync(userId, externalSessionId.Trim(), cancellationToken);

        return row is null ? (null, null) : (row.CustomerId, row.StoreId);
    }

}

internal sealed record BusinessContextRow(Guid? CustomerId, Guid? StoreId);
