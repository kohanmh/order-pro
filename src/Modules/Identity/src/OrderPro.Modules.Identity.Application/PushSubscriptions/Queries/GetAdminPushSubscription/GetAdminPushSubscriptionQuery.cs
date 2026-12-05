using OrderPro.Modules.Identity.Domain.PushSubscriptions;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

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

internal sealed class GetAdminPushSubscriptionQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminPushSubscriptionQuery, PushSubscriptionAdminResponse>
{
    public async Task<Result<PushSubscriptionAdminResponse>> Handle(
        GetAdminPushSubscriptionQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                p.Id,
                p.UserId,
                u.Mobile AS UserMobile,
                LTRIM(RTRIM(ISNULL(u.FirstName, '') + N' ' + ISNULL(u.LastName, ''))) AS UserName,
                p.Endpoint AS EndpointHost,
                p.IsActive,
                p.CreatedAtUtc,
                p.UpdatedAtUtc
            FROM [identity].PushSubscriptions AS p
            LEFT JOIN [identity].Users AS u ON u.Id = p.UserId
            WHERE p.Id = @Id;
            """;

        PushSubscriptionAdminResponse? row =
            await connection.QuerySingleOrDefaultAsync<PushSubscriptionAdminResponse>(new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));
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
