using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.FieldSales.Application.Verification;

using OrderPro.Modules.FieldSales.Application.VerificationPolicy.Queries.GetVerificationPolicies;
using OrderPro.Modules.FieldSales.Application.VerificationPolicy;
using OrderPro.Modules.FieldSales.Application.VerificationPolicy.Queries;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.FieldSales.Application.Verification.Queries.Persistence;

namespace OrderPro.Modules.FieldSales.Infrastructure.Verification.Queries;

internal sealed partial class VerificationPolicyQueryRepository
{
    public async Task<List<VerificationPolicyMapper.PolicyRow>> GetVerificationPoliciesAsync(string? search, bool? isDefault, string? mode, CancellationToken cancellationToken)
    {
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

        var rows =
            (await executor.QueryAsync<VerificationPolicyMapper.PolicyRow>(QueryConsistency.Eventual, "fieldsales.GetVerificationPolicies.QueryAsync", sql, new { Search = search, IsDefault = isDefault, Mode = mode }, cancellationToken)).ToList();
        return rows;
    }
}
