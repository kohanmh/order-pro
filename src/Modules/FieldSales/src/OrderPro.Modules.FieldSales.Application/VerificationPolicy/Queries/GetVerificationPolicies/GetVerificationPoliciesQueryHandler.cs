using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.FieldSales.Application.Verification;

namespace OrderPro.Modules.FieldSales.Application.VerificationPolicy.Queries.GetVerificationPolicies;

internal sealed class GetVerificationPoliciesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetVerificationPoliciesQuery, IReadOnlyList<VisitVerificationPolicyResponse>>
{
    public async Task<Result<IReadOnlyList<VisitVerificationPolicyResponse>>> Handle(
        GetVerificationPoliciesQuery request,
        CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT p.Id, p.Name, p.IsDefault, p.GpsEnabled, p.GpsMaxDistanceMeters, p.NfcEnabled, p.QrEnabled,
                   p.Mode, p.AllowSupervisorOverride, p.CreatedAtUtc, p.UpdatedAtUtc, p.RowVersion
            FROM [fieldsales].VisitVerificationPolicies AS p
            WHERE
                (
                    @Search IS NULL
                    OR LOWER(p.Name) LIKE N'%' + LOWER(@Search) + N'%'
                    OR CONVERT(nvarchar(36), p.Id) LIKE N'%' + @Search + N'%'
                )
                AND (@IsDefault IS NULL OR p.IsDefault = @IsDefault)
                AND (@Mode IS NULL OR p.Mode = @Mode)
            ORDER BY p.IsDefault DESC, p.Name;
            """;

        List<VerificationPolicyMapper.PolicyRow> rows =
            (await connection.QueryAsync<VerificationPolicyMapper.PolicyRow>(
                new CommandDefinition(
                    sql,
                    new
                    {
                        Search = search,
                        request.IsDefault,
                        request.Mode
                    },
                    cancellationToken: cancellationToken))).AsList();
        return rows.Select(row => VerificationPolicyMapper.Map(row)).ToList();
    }
}

public sealed record GetVerificationPoliciesQuery(
    string SearchTerm = "",
    bool? IsDefault = null,
    string? Mode = null) : IQuery<IReadOnlyList<VisitVerificationPolicyResponse>>;
