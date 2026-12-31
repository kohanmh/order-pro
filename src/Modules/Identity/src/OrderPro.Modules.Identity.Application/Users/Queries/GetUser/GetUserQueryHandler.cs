using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

using OrderPro.Modules.Identity.Application.Users.Queries;

namespace OrderPro.Modules.Identity.Application.Users.Queries.GetUser;

internal sealed class GetUserQueryHandler(IUserLookupQueryRepository queries)
    : IQueryHandler<GetUserQuery, UserResponse>
{
    public async Task<Result<UserResponse>> Handle(GetUserQuery request, CancellationToken cancellationToken)
    {



        UserResponse? user = await queries.GetUserAsync(request.UserId, cancellationToken);

        if (user is null)
        {
            return Result.Failure<UserResponse>(UserErrors.NotFound(request.UserId));
        }

        return user;
    }
}
