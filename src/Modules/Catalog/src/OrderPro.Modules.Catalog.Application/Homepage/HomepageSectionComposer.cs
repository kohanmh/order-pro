
using OrderPro.Modules.Catalog.Domain.HomepageSections;
namespace OrderPro.Modules.Catalog.Application.Homepage;

internal static class HomepageSectionComposer
{
    public static void ApplyCollections(
        HomepageSection section,
        IReadOnlyList<Guid> productIds,
        IReadOnlyList<Guid> customerIds,
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds)
    {
        section.ReplaceProducts(productIds.Select((id, index) => (id, index)).ToArray());
        section.ReplaceAudienceRestrictions(
        [
            .. customerIds.Select(id => (HomepageAudienceKind.Customer, id)),
            .. customerCategoryIds.Select(id => (HomepageAudienceKind.CustomerCategory, id)),
            .. storeCategoryIds.Select(id => (HomepageAudienceKind.StoreCategory, id))
        ]);
    }
}
