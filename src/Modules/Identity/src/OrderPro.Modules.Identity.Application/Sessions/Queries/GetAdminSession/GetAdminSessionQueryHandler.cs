using OrderPro.Modules.Identity.Domain.Sessions;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using OrderPro.Modules.Identity.Application.Devices;
using OrderPro.Modules.Identity.Application.Session.Queries.GetAdminSessions;

using OrderPro.Modules.Identity.Application.Session.Queries;

namespace OrderPro.Modules.Identity.Application.Session.Queries.GetAdminSession;

internal sealed class GetAdminSessionQueryHandler(ISessionAdminQueryRepository queries)
    : IQueryHandler<GetAdminSessionQuery, SessionAdminItemResponse>
{
    public async Task<Result<SessionAdminItemResponse>> Handle(
        GetAdminSessionQuery request,
        CancellationToken cancellationToken)
    {


        SessionAdminListRow? row =
            await queries.GetByIdAsync(request.Id, cancellationToken);
        if (row is null)
        {
            return Result.Failure<SessionAdminItemResponse>(SessionErrors.NotFound);
        }

        return new SessionAdminItemResponse(
            row.Id,
            row.UserId,
            row.UserMobile,
            row.UserName,
            row.DeviceId,
            DeviceDisplayName.ForList(row.DeviceName),
            row.ClientType,
            row.Status,
            row.IpAddress,
            row.UserAgent,
            row.IsActive,
            row.CreatedAtUtc,
            row.LastSeenUtc,
            row.ExpiresAtUtc);
    }
}

internal sealed record SessionAdminListRow(
    Guid Id,
    Guid UserId,
    string? UserMobile,
    string? UserName,
    Guid? DeviceId,
    string? DeviceName,
    string ClientType,
    string Status,
    string? IpAddress,
    string? UserAgent,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime? LastSeenUtc,
    DateTime ExpiresAtUtc);
