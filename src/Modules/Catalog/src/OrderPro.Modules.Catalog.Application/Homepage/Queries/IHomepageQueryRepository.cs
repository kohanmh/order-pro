using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using static OrderPro.Modules.Catalog.Application.Homepage.Queries.GetHomepage.GetHomepageQueryHandler;
using OrderPro.Modules.Catalog.Application.Homepage.Queries.GetAdminHomepageSection;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Catalog.Application.Homepage.Queries.GetAdminHomepageSectionProducts;
using OrderPro.Modules.Catalog.Application.Homepage.Queries.GetAdminHomepageSections;

namespace OrderPro.Modules.Catalog.Application.Homepage.Queries;

internal interface IHomepageQueryRepository : IQueryRepository
{
    Task<(int TotalCount, List<SectionRow> Items)> GetAdminHomepageSectionsAsync(string term, int page, int pageSize, CancellationToken cancellationToken);

    Task<(int TotalCount, List<GetAdminHomepageSectionProductsQueryHandler.Row> Items)> GetAdminHomepageSectionProductsAsync(string term, Guid? sectionId, int page, int pageSize, CancellationToken cancellationToken);

    Task<(GetAdminHomepageSectionQueryHandler.SectionRow? Section, IReadOnlyList<HomepageSectionNamedRef> Products, IReadOnlyList<GetAdminHomepageSectionQueryHandler.AudienceRow> Audiences)>
        LoadAdminSectionAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<ActiveSectionRow>> LoadActiveSectionsAsync(DateTime now, CancellationToken cancellationToken);

    Task<IReadOnlyList<RestrictionRow>> LoadSectionRestrictionsAsync(Guid[] ids, CancellationToken cancellationToken);

    Task<IReadOnlyList<CuratedRow>> LoadCuratedProductsAsync(Guid[] ids, CancellationToken cancellationToken);

    Task<IReadOnlyList<CategoryTreeRow>> LoadActiveCategoryTreeAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<CategoryProductRow>> LoadCategoryProductsAsync(Guid[] ids, CancellationToken cancellationToken);
}
