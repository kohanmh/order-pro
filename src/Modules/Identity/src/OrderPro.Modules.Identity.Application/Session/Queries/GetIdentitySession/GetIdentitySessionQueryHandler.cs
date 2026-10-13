using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUser;
using OrderPro.Modules.Identity.Domain.Settings;
using OrderPro.Modules.Identity.Domain.Users;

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
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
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
                 IsApprover AS {nameof(UserResponse.IsApprover)},
                 IsAdmin AS {nameof(UserResponse.IsAdmin)},
                 IsSuperuser AS {nameof(UserResponse.IsSuperuser)},
                 CASE [Status]
                    WHEN 0 THEN N'در انتظار تایید'
                    WHEN 1 THEN N'فعال'
                    WHEN 2 THEN N'غیر فعال'
                    ELSE N'Unknown'
                END AS [{nameof(UserResponse.Status)}]
             FROM [identity].Users
             WHERE id = @UserId
             """;

        UserResponse? user = await connection.QuerySingleOrDefaultAsync<UserResponse>(
            new CommandDefinition(sql, new { request.UserId }, cancellationToken: cancellationToken));
        if (user is null)
        {
            return Result.Failure<IdentitySessionResponse>(UserErrors.NotFound(request.UserId));
        }

        IReadOnlyList<RuntimeSetting> rows = await settings.ListAsync(cancellationToken);
        IReadOnlyDictionary<string, string> map = rows
            .GroupBy(item => item.Key, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Last().Value, StringComparer.Ordinal);

        string[] permissions = request.Permissions
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(item => item, StringComparer.Ordinal)
            .ToArray();

        return new IdentitySessionResponse(user, permissions, map);
    }
}
