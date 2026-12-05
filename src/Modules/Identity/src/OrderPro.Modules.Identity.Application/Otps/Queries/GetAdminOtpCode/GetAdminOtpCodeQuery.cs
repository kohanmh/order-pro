using OrderPro.Modules.Identity.Domain.Otps;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.Application.Otps.Queries.GetAdminOtpCode;

public sealed record GetAdminOtpCodeQuery(Guid Id) : IQuery<OtpCodeAdminResponse>;

public sealed record OtpCodeAdminResponse(
    Guid Id,
    string Mobile,
    bool IsUsed,
    DateTime CreatedAtUtc,
    DateTime ExpiresAtUtc);

internal sealed class GetAdminOtpCodeQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminOtpCodeQuery, OtpCodeAdminResponse>
{
    public async Task<Result<OtpCodeAdminResponse>> Handle(
        GetAdminOtpCodeQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT o.Id, o.Mobile, o.IsUsed, o.CreatedAtUtc, o.ExpiresAtUtc
            FROM [identity].OtpCodes AS o
            WHERE o.Id = @Id;
            """;

        OtpCodeAdminResponse? row = await connection.QuerySingleOrDefaultAsync<OtpCodeAdminResponse>(new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));
        return row is null
            ? Result.Failure<OtpCodeAdminResponse>(OtpErrors.NotFound)
            : row;
    }
}
