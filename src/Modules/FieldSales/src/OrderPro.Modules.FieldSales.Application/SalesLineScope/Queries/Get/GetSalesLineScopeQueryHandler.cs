using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Domain.SalesLines;
using OrderPro.Modules.FieldSales.Domain.Visitors;

namespace OrderPro.Modules.FieldSales.Application.SalesLineScope.Queries.Get;

internal sealed class GetSalesLineScopeQueryHandler(
    IVisitorProfileRepository visitorProfiles,
    ISalesLineRepository salesLines,
    IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetSalesLineScopeQuery, SalesLineScopeResponse>
{
    public async Task<Result<SalesLineScopeResponse>> Handle(
        GetSalesLineScopeQuery request,
        CancellationToken cancellationToken)
    {
        VisitorProfile? profile = await visitorProfiles.GetBySubjectAsync(request.SubjectId, cancellationToken);
        if (profile is null || !profile.IsActive)
        {
            return new SalesLineScopeResponse(false, null, []);
        }

        if (!profile.SalesLineId.HasValue)
        {
            return new SalesLineScopeResponse(false, null, [])
            {
                VendorBranchId = profile.VendorBranchId
            };
        }

        SalesLine? line = await salesLines.GetAsync(profile.SalesLineId.Value, cancellationToken);
        Guid? resolved = SalesLineAccessPolicy.ResolveLineId(true, true, profile.SalesLineId, line?.IsActive == true);
        if (!resolved.HasValue)
        {
            return new SalesLineScopeResponse(false, null, [])
            {
                VendorBranchId = profile.VendorBranchId
            };
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT DISTINCT p.ProductId
            FROM [fieldsales].SalesLineProducts AS p
            WHERE p.SalesLineId = @SalesLineId;
            """;

        Guid[] products = (await connection.QueryAsync<Guid>(new CommandDefinition(sql, new { SalesLineId = resolved.Value }, cancellationToken: cancellationToken))).ToArray();
        return products.Length == 0
            ? new SalesLineScopeResponse(false, resolved, [])
            {
                VendorBranchId = line!.VendorBranchId
            }
            : new SalesLineScopeResponse(true, resolved, products)
            {
                VendorBranchId = line!.VendorBranchId
            };
    }
}
