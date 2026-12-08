using OrderPro.BuildingBlocks.Application.Storage;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.LookupVendorProfiles;

internal sealed class LookupVendorProfilesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IStorageProvider storage)
    : IQueryHandler<LookupVendorProfilesQuery, IReadOnlyList<VendorProfileResponse>>
{
    public async Task<Result<IReadOnlyList<VendorProfileResponse>>> Handle(
        LookupVendorProfilesQuery request,
        CancellationToken cancellationToken)
    {
        if (request.VendorIds is null || request.VendorIds.Count == 0)
        {
            return Result.Success<IReadOnlyList<VendorProfileResponse>>([]);
        }

        Guid[] ids = [.. request.VendorIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0)
        {
            return Result.Success<IReadOnlyList<VendorProfileResponse>>([]);
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            $"""
            SELECT
                v.[Id] AS {nameof(VendorRow.Id)},
                v.[Name] AS {nameof(VendorRow.Name)},
                v.[ImagePath] AS {nameof(VendorRow.ImagePath)}
            FROM [pricing].Vendors AS v
            WHERE v.[Id] IN @Ids;
            """;

        List<VendorRow> rows = (await connection.QueryAsync<VendorRow>(
            new CommandDefinition(sql, new { Ids = ids }, cancellationToken: cancellationToken))).AsList();

        return Result.Success<IReadOnlyList<VendorProfileResponse>>(
        [
            .. rows.Select(row => new VendorProfileResponse(
                row.Id,
                row.Name,
                string.IsNullOrEmpty(row.ImagePath) ? null : storage.ToPublicPath(row.ImagePath)))
        ]);
    }

    private sealed record VendorRow(Guid Id, string Name, string? ImagePath);
}
