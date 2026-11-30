using System.Data.Common;
using System.Text.Json;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetActiveVendorIds;

internal sealed class GetActiveVendorIdsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetActiveVendorIdsQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(
        GetActiveVendorIdsQuery request,
        CancellationToken cancellationToken)
    {
        Guid[] ids = [.. request.VendorIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        const string sql =
            """
            SELECT v.Id
            FROM [pricing].Vendors AS v
            INNER JOIN OPENJSON(@VendorIdsJson) WITH (Id uniqueidentifier '$') AS requested
                ON requested.Id = v.Id
            WHERE v.IsActive = 1;
            """;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        IEnumerable<Guid> active = await connection.QueryAsync<Guid>(
            new CommandDefinition(sql, new { VendorIdsJson = JsonSerializer.Serialize(ids) },
                cancellationToken: cancellationToken));
        return Result.Success<IReadOnlyList<Guid>>([.. active]);
    }
}
