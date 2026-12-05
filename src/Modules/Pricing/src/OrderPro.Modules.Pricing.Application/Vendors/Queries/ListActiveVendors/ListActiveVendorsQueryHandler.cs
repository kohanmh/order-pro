using OrderPro.BuildingBlocks.Application.Storage;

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
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            $"""
            SELECT
                v.[Id] AS {nameof(VendorRow.Id)},
                v.[Name] AS {nameof(VendorRow.Name)},
                v.[ImagePath] AS {nameof(VendorRow.ImagePath)}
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
