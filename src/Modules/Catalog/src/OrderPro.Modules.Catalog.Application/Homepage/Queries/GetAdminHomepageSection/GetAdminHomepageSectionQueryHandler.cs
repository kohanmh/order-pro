using OrderPro.Modules.Catalog.Domain.HomepageSections;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Homepage.Queries.GetAdminHomepageSection;

internal sealed class GetAdminHomepageSectionQueryHandler(
    IHomepageQueryRepository repository,
    ICustomerDirectoryApi customerApi)
    : IQueryHandler<GetAdminHomepageSectionQuery, HomepageSectionAdminDetailResponse>
{
    public async Task<Result<HomepageSectionAdminDetailResponse>> Handle(
        GetAdminHomepageSectionQuery request,
        CancellationToken cancellationToken)
    {
        (SectionRow? row, IReadOnlyList<HomepageSectionNamedRef> products, IReadOnlyList<AudienceRow> audiences) =
            await repository.LoadAdminSectionAsync(request.Id, cancellationToken);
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

    internal sealed record SectionRow(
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

    internal sealed record AudienceRow(string Kind, Guid AudienceId);
}
