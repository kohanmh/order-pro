using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Categories.Queries;
using OrderPro.Modules.Catalog.Application.Categories.Queries.GetAdminCategories;
using OrderPro.Modules.Catalog.Application.Categories.Queries.GetAdminCategory;
using OrderPro.Modules.Catalog.Application.Categories.Queries.GetAllCategories;
using OrderPro.Modules.Catalog.Application.Categories.Queries.GetCategories;
using OrderPro.Modules.Catalog.Application.Categories.Queries.GetCategoriesByIds;
using OrderPro.Modules.Catalog.Application.Categories.Queries.GetRootCategories;
using OrderPro.Modules.Ordering.PublicApi;
using static OrderPro.Modules.Catalog.Application.Categories.Queries.GetAdminCategory.GetAdminCategoryQueryHandler;

namespace OrderPro.Modules.Catalog.UnitTests.Products;

public sealed class AdminCategoryOrderMethodTests
{
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task Enriches_only_authorized_nonempty_batches_in_restriction_order(bool allowed, bool empty)
    {
        var category = Guid.NewGuid();
        var payment = Guid.NewGuid();
        var missing = Guid.NewGuid();
        var delivery = Guid.NewGuid();
        CancellationToken token = TestContext.Current.CancellationToken;
        var ordering = new Ordering(payment, missing, delivery, token);
        var handler = new GetAdminCategoryQueryHandler(
            new Categories(category, payment, missing, delivery, empty), ordering, new SearchProductsImageTests.FakeStorage());

        Result<CategoryAdminDetailResponse> result = await handler.Handle(new GetAdminCategoryQuery(category, allowed), token);

        Assert.True(result.IsSuccess);
        Assert.Equal(allowed && !empty ? 1 : 0, ordering.PaymentCalls);
        Assert.Equal(allowed && !empty ? 1 : 0, ordering.DeliveryCalls);
        Assert.Equal(empty ? [] : new[] { missing, payment, payment }, result.Value.PaymentMethods.Select(row => row.Id));
        if (!empty)
        {
            Assert.Equal(string.Empty, result.Value.PaymentMethods[0].Name);
            Assert.Equal(allowed ? "Payment" : string.Empty, result.Value.PaymentMethods[1].Name);
            Assert.Equal(allowed ? "Delivery" : string.Empty, Assert.Single(result.Value.DeliveryMethods).Name);
        }
    }

    private sealed class Ordering(Guid payment, Guid missing, Guid delivery, CancellationToken token) : IOrderingMethodsApi
    {
        public int PaymentCalls { get; private set; }
        public int DeliveryCalls { get; private set; }

        public Task<IReadOnlyDictionary<Guid, string>> GetPaymentMethodNamesAsync(
            IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
        {
            PaymentCalls++;
            Assert.Equal(new[] { missing, payment }, ids);
            Assert.Equal(token, cancellationToken);
            return Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string> { [payment] = "Payment" });
        }

        public Task<IReadOnlyDictionary<Guid, string>> GetDeliveryMethodNamesAsync(
            IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
        {
            DeliveryCalls++;
            Assert.Equal(delivery, Assert.Single(ids));
            Assert.Equal(token, cancellationToken);
            return Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string> { [delivery] = "Delivery" });
        }
    }

    private sealed class Categories(Guid category, Guid payment, Guid missing, Guid delivery, bool empty) : ICategoryQueryRepository
    {
        public Task<(CategoryRow? Header, IReadOnlyList<RestrictionRow> Children, IReadOnlyList<RestrictionRow> Related)>
            LoadAdminCategoryAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult<(CategoryRow?, IReadOnlyList<RestrictionRow>, IReadOnlyList<RestrictionRow>)>((
                new(category, "Category", "category", null, null, null, null, "", 0, null, null, null, true, DateTime.UnixEpoch, []),
                empty ? [] : [new(category, "Payment", missing), new(category, "Payment", payment), new(category, "Payment", payment)],
                empty ? [] : [new(category, "Delivery", delivery)]));

        public Task<List<GetAdminCategoriesQueryHandler.CategoryRow>> GetAdminCategoriesAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<List<AllCategoryResponse>> GetAllCategoriesAsync(Guid? parentId, string? search, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<List<GetCategoriesByIdsQueryHandler.CategoryLookupRow>> GetCategoriesByIdsAsync(Guid[] ids, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<(int TotalCount, List<GetRootCategoriesQueryHandler.CategoryRow> Items)> GetRootCategoriesAsync(string term, string normalized, int page, int pageSize, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<(int TotalCount, List<GetCategoriesQueryHandler.CategoryRow> Items)> GetCategoriesAsync(string term, string normalized, int page, int pageSize, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
