using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.ListActiveVendors;

internal sealed class ListActiveVendorsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IStorageProvider storage)
    : IQueryHandler<ListActiveVendorsQuery, IReadOnlyList<ActiveVendorResponse>>
{
    public async Task<Result<IReadOnlyList<ActiveVendorResponse>>> Handle(
        ListActiveVendorsQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        const string sql =
            """
            SELECT
                v.[Id],
                v.[Name],
                v.[ImagePath]
            FROM [pricing].Vendors AS v
            WHERE v.[IsActive] = 1
            ORDER BY v.[Name] ASC, v.[Id] ASC;
            """;

        List<VendorRow> rows = (await connection.QueryAsync<VendorRow>(
            new CommandDefinition(sql, cancellationToken: cancellationToken)))
            .AsList();

        ActiveVendorResponse[] items =
        [
            .. rows.Select(row => new ActiveVendorResponse(
                row.Id,
                row.Name,
                string.IsNullOrEmpty(row.ImagePath) ? null : storage.ToPublicPath(row.ImagePath)))
        ];

        return items;
    }

    private sealed record VendorRow(Guid Id, string Name, string? ImagePath);
}
