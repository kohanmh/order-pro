using OrderPro.Modules.Identity.Domain.RuntimeSettings;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUser;

namespace OrderPro.Modules.Identity.Application.Session.Queries.GetIdentitySession;

internal sealed class GetIdentitySessionQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IRuntimeSettingRepository settings)
    : IQueryHandler<GetIdentitySessionQuery, IdentitySessionResponse>
{
    public async Task<Result<IdentitySessionResponse>> Handle(
        GetIdentitySessionQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            $"""
             SELECT
                 Id AS {nameof(UserResponse.Id)},
                 FirstName AS {nameof(UserResponse.FirstName)},
                 LastName AS {nameof(UserResponse.LastName)},
                 Mobile AS {nameof(UserResponse.Mobile)},
                 Username AS {nameof(UserResponse.Username)},
                 Email AS {nameof(UserResponse.Email)},
                 Position AS {nameof(UserResponse.Position)},
                 EmailVerified AS {nameof(UserResponse.EmailVerified)},
                 MobileVerified AS {nameof(UserResponse.MobileVerified)},
                 CASE [Status]
                    WHEN 0 THEN N'در انتظار تایید'
                    WHEN 1 THEN N'فعال'
                    WHEN 2 THEN N'غیر فعال'
                    ELSE N'Unknown'
                END AS [{nameof(UserResponse.Status)}]
             FROM [identity].Users
             WHERE id = @UserId OR IdentityId = @UserId
             """;

        UserResponse? user = await connection.QuerySingleOrDefaultAsync<UserResponse>(
            new CommandDefinition(sql, new { request.UserId }, cancellationToken: cancellationToken));
        if (user is null)
        {
            return Result.Failure<IdentitySessionResponse>(UserErrors.NotFound(request.UserId));
        }

        (Guid? customerId, Guid? storeId) = await ReadBusinessContextAsync(
            connection,
            request.UserId,
            request.ExternalSessionId,
            cancellationToken);

        IReadOnlyList<RuntimeSetting> rows = await settings.ListAsync(cancellationToken);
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

    private static async Task<(Guid? CustomerId, Guid? StoreId)> ReadBusinessContextAsync(
        DbConnection connection,
        Guid userId,
        string? externalSessionId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(externalSessionId))
        {
            return (null, null);
        }

        const string sql =
            """
            SELECT TOP (1)
                CustomerId,
                StoreId
            FROM [identity].Sessions
            WHERE UserId = @UserId
              AND ExternalSessionId = @ExternalSessionId
              AND Status IN (N'Active', N'PendingDeviceValidation')
            """;

        BusinessContextRow? row = await connection.QuerySingleOrDefaultAsync<BusinessContextRow>(
            new CommandDefinition(
                sql,
                new { UserId = userId, ExternalSessionId = externalSessionId.Trim() },
                cancellationToken: cancellationToken));

        return row is null ? (null, null) : (row.CustomerId, row.StoreId);
    }

    private sealed record BusinessContextRow(Guid? CustomerId, Guid? StoreId);
}
