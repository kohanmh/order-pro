using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;

using OrderPro.Modules.Identity.Application.Users.Queries;

namespace OrderPro.Modules.Identity.Application.Users.Queries.GetUserSummary;

internal sealed class GetUserSummaryQueryHandler(IUserLookupQueryRepository queries)
    : IQueryHandler<GetUserSummaryQuery, UserSummaryResponse>
{
    public async Task<Result<UserSummaryResponse>> Handle(
        GetUserSummaryQuery request,
        CancellationToken cancellationToken)
    {



        UserSummaryResponse? summary = await queries.GetSummaryAsync(request.UserId, cancellationToken);

        if (summary is null)
        {
            return Result.Failure<UserSummaryResponse>(UserErrors.NotFound(request.UserId));
        }

        return summary;
    }
}
