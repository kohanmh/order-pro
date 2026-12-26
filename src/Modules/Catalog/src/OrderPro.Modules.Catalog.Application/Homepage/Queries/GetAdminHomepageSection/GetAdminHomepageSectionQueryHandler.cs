using OrderPro.Modules.Catalog.Domain.HomepageSections;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Homepage.Queries.GetAdminHomepageSection;

internal sealed class GetAdminHomepageSectionQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerDirectoryApi customerApi)
    : IQueryHandler<GetAdminHomepageSectionQuery, HomepageSectionAdminDetailResponse>
{
    public async Task<Result<HomepageSectionAdminDetailResponse>> Handle(
        GetAdminHomepageSectionQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                s.Id,
                s.Title,
                s.DisplayType,
                s.MaxProducts,
                s.CategoryId,
                c.Name AS CategoryName,
                s.SortOrder,
                s.IsActive,
                s.StartsAtUtc,
                s.EndsAtUtc,
                s.CreatedAtUtc,
                s.UpdatedAtUtc,
                s.RowVersion
            FROM [catalog].HomepageSections AS s
            LEFT JOIN [catalog].Categories AS c ON c.Id = s.CategoryId
            WHERE s.Id = @Id;

            SELECT
                p.Id,
                p.Name
            FROM [catalog].HomepageSectionProducts AS sp
            INNER JOIN [catalog].Products AS p ON p.Id = sp.ProductId
            WHERE sp.SectionId = @Id
            ORDER BY sp.SortOrder ASC, p.Name ASC;

            SELECT Kind, AudienceId
            FROM [catalog].HomepageAudienceRestrictions
            WHERE SectionId = @Id;
            """;

        await using SqlMapper.GridReader grid = await connection.QueryMultipleAsync(new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));
        SectionRow? row = await grid.ReadSingleOrDefaultAsync<SectionRow>();
        List<HomepageSectionNamedRef> products =
            (await grid.ReadAsync<HomepageSectionNamedRef>()).AsList();
        List<AudienceRow> audiences = (await grid.ReadAsync<AudienceRow>()).AsList();
        if (row is null)
        {
            return Result.Failure<HomepageSectionAdminDetailResponse>(HomepageSectionErrors.NotFound(request.Id));
        }

        Guid[] customerIds = AudienceIds(audiences, nameof(HomepageAudienceKind.Customer));
        Guid[] customerCategoryIds = AudienceIds(audiences, nameof(HomepageAudienceKind.CustomerCategory));
        Guid[] storeCategoryIds = AudienceIds(audiences, nameof(HomepageAudienceKind.StoreCategory));

        Task<IReadOnlyDictionary<Guid, string>> customerNamesTask =
            customerApi.GetCustomerNamesAsync(customerIds, cancellationToken);
        Task<IReadOnlyDictionary<Guid, string>> customerCategoryNamesTask =
            customerApi.GetCustomerCategoryNamesAsync(customerCategoryIds, cancellationToken);
        Task<IReadOnlyDictionary<Guid, string>> storeCategoryNamesTask =
            customerApi.GetStoreCategoryNamesAsync(storeCategoryIds, cancellationToken);
        await Task.WhenAll(customerNamesTask, customerCategoryNamesTask, storeCategoryNamesTask);

        return new HomepageSectionAdminDetailResponse(
            row.Id,
            row.Title,
            row.DisplayType,
            row.MaxProducts,
            row.SortOrder,
            row.IsActive,
            row.StartsAtUtc,
            row.EndsAtUtc,
            row.CreatedAtUtc,
            row.UpdatedAtUtc,
            Convert.ToBase64String(row.RowVersion),
            row.CategoryId is Guid categoryId
                ? new HomepageSectionNamedRef(categoryId, row.CategoryName ?? string.Empty)
                : null,
            products,
            Named(customerIds, await customerNamesTask),
            Named(customerCategoryIds, await customerCategoryNamesTask),
            Named(storeCategoryIds, await storeCategoryNamesTask));
    }

    private static Guid[] AudienceIds(IReadOnlyList<AudienceRow> rows, string kind) =>
        [.. rows.Where(row => row.Kind == kind).Select(row => row.AudienceId)];

    private static HomepageSectionNamedRef[] Named(
        IReadOnlyList<Guid> ids,
        IReadOnlyDictionary<Guid, string> names) =>
        [.. ids.Select(id => new HomepageSectionNamedRef(id, names.GetValueOrDefault(id, string.Empty)))];

    private sealed record SectionRow(
        Guid Id,
        string Title,
        string DisplayType,
        int MaxProducts,
        Guid? CategoryId,
        string? CategoryName,
        int SortOrder,
        bool IsActive,
        DateTime? StartsAtUtc,
        DateTime? EndsAtUtc,
        DateTime CreatedAtUtc,
        DateTime UpdatedAtUtc,
        byte[] RowVersion);

    private sealed record AudienceRow(string Kind, Guid AudienceId);
}
