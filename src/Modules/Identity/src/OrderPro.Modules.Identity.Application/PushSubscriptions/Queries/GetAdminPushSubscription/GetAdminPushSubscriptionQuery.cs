using OrderPro.Modules.Identity.Domain.PushSubscriptions;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

using OrderPro.Modules.Identity.Application.PushSubscriptions.Queries;

namespace OrderPro.Modules.Identity.Application.PushSubscriptions.Queries.GetAdminPushSubscription;

public sealed record GetAdminPushSubscriptionQuery(Guid Id) : IQuery<PushSubscriptionAdminResponse>;

public sealed record PushSubscriptionAdminResponse(
    Guid Id,
    Guid UserId,
    string? UserMobile,
    string? UserName,
    string EndpointHost,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

internal sealed class GetAdminPushSubscriptionQueryHandler(IPushSubscriptionAdminQueryRepository queries)
    : IQueryHandler<GetAdminPushSubscriptionQuery, PushSubscriptionAdminResponse>
{
    public async Task<Result<PushSubscriptionAdminResponse>> Handle(
        GetAdminPushSubscriptionQuery request,
        CancellationToken cancellationToken)
    {


        PushSubscriptionAdminResponse? row =
            await queries.GetByIdAsync(request.Id, cancellationToken);
        if (row is null)
        {
            return Result.Failure<PushSubscriptionAdminResponse>(PushSubscriptionErrors.NotFound(request.Id));
        }

        string host = Uri.TryCreate(row.EndpointHost, UriKind.Absolute, out Uri? uri) && !string.IsNullOrWhiteSpace(uri.Host)
            ? uri.Host
            : "—";
        return row with { EndpointHost = host };
    }
}
