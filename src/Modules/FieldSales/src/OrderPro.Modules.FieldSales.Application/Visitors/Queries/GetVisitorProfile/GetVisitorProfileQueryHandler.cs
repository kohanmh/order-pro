using OrderPro.Modules.FieldSales.Application.Visitors.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Identity;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using Visitor = OrderPro.Modules.FieldSales.Domain.Visitors.VisitorProfile;

namespace OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetVisitorProfile;

internal sealed class GetVisitorProfileQueryHandler(
    IVisitorQueryRepository visitorProfiles,
    IUserDirectoryClient users)
    : IQueryHandler<GetVisitorProfileQuery, VisitorMeResponse>
{
    public async Task<Result<VisitorMeResponse>> Handle(
        GetVisitorProfileQuery request,
        CancellationToken cancellationToken)
    {
        Result<VisitorScopeRow> visitor = await VisitorLookup.GetActiveAsync(
            visitorProfiles,
            request.SubjectId,
            cancellationToken);
        if (visitor.IsFailure)
        {
            return Result.Failure<VisitorMeResponse>(visitor.Error);
        }

        ProfileRow? row = await visitorProfiles.GetVisitorProfileAsync(visitor.Value.Id, cancellationToken);
        if (row is null)
        {
            return Result.Failure<VisitorMeResponse>(VisitorErrors.NotActive);
        }

        IReadOnlyDictionary<Guid, string> userNames = await users.GetUserNamesAsync(
            [row.UserId],
            request.AccessToken,
            cancellationToken);
        userNames.TryGetValue(row.UserId, out string? userName);

        return new VisitorMeResponse(
            row.Id,
            row.Code,
            userName ?? string.Empty,
            row.SupervisorId,
            row.SupervisorName ?? string.Empty,
            row.SalesLineId,
            row.SalesLineName ?? string.Empty,
            row.VendorBranchId);
    }


}
