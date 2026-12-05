using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Verification;

namespace OrderPro.Modules.FieldSales.Application.VerificationPolicy.Queries.GetVerificationPolicies;

internal sealed class GetVerificationPoliciesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetVerificationPoliciesQuery, IReadOnlyList<VisitVerificationPolicyResponse>>
{
    public async Task<Result<IReadOnlyList<VisitVerificationPolicyResponse>>> Handle(
        GetVerificationPoliciesQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT p.Id, p.Name, p.IsDefault, p.GpsEnabled, p.GpsMaxDistanceMeters, p.NfcEnabled, p.QrEnabled,
                   p.Mode, p.AllowSupervisorOverride, p.CreatedAtUtc, p.UpdatedAtUtc, p.RowVersion
            FROM [fieldsales].VisitVerificationPolicies AS p
            ORDER BY p.IsDefault DESC, p.Name;
            """;

        List<VerificationPolicyMapper.PolicyRow> rows =
            (await connection.QueryAsync<VerificationPolicyMapper.PolicyRow>(new CommandDefinition(sql, cancellationToken: cancellationToken))).AsList();
        return rows.Select(row => VerificationPolicyMapper.Map(row)).ToList();
    }
}

public sealed record GetVerificationPoliciesQuery() : IQuery<IReadOnlyList<VisitVerificationPolicyResponse>>;
