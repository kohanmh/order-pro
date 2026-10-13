using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Domain.Users;

namespace OrderPro.Modules.Identity.Application.Users.Queries.GetUser;

internal sealed class GetUserQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetUserQuery, UserResponse>
{
    public async Task<Result<UserResponse>> Handle(GetUserQuery request, CancellationToken cancellationToken)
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

        UserResponse? user = await connection.QuerySingleOrDefaultAsync<UserResponse>(sql, request);

        if (user is null)
        {
            return Result.Failure<UserResponse>(UserErrors.NotFound(request.UserId));
        }

        return user;
    }
}
