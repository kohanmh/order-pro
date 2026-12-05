using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Identity;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using Visitor = OrderPro.Modules.FieldSales.Domain.Visitors.VisitorProfile;

namespace OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetVisitorProfile;

internal sealed class GetVisitorProfileQueryHandler(
    IVisitorProfileRepository visitorProfiles,
    IDbConnectionFactory dbConnectionFactory,
    IUserDirectoryClient users)
    : IQueryHandler<GetVisitorProfileQuery, VisitorMeResponse>
{
    public async Task<Result<VisitorMeResponse>> Handle(
        GetVisitorProfileQuery request,
        CancellationToken cancellationToken)
    {
        Result<Visitor> visitor = await VisitorLookup.GetActiveAsync(
            visitorProfiles,
            request.SubjectId,
            cancellationToken);
        if (visitor.IsFailure)
        {
            return Result.Failure<VisitorMeResponse>(visitor.Error);
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                p.Id,
                p.UserId,
                p.Code,
                p.SupervisorId,
                supervisor.Code AS SupervisorName,
                p.SalesLineId,
                line.Name AS SalesLineName,
                p.VendorBranchId
            FROM [fieldsales].VisitorProfiles AS p
            LEFT JOIN [fieldsales].VisitorProfiles AS supervisor ON supervisor.Id = p.SupervisorId
            LEFT JOIN [fieldsales].SalesLines AS line ON line.Id = p.SalesLineId
            WHERE p.Id = @Id;
            """;

        ProfileRow? row = await connection.QuerySingleOrDefaultAsync<ProfileRow>(
            new CommandDefinition(
                sql,
                new { visitor.Value.Id },
                cancellationToken: cancellationToken));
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

    private sealed record ProfileRow(
        Guid Id,
        Guid UserId,
        string Code,
        Guid? SupervisorId,
        string? SupervisorName,
        Guid? SalesLineId,
        string? SalesLineName,
        Guid? VendorBranchId);
}
