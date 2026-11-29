using OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.UnitTests.Products;

public sealed class StorefrontPageOrderTests
{
    [Fact]
    public void Rank_moves_in_stock_products_only_within_the_selected_page()
    {
        ProductCardResponse[] page =
        [
            new() { Id = Guid.Parse("00000000-0000-0000-0000-000000000002"), Name = "Same", InStock = false },
            new() { Id = Guid.Parse("00000000-0000-0000-0000-000000000001"), Name = "Same", InStock = true },
            new() { Id = Guid.Parse("00000000-0000-0000-0000-000000000003"), Name = "Last", InStock = true }
        ];

        IReadOnlyList<ProductCardResponse> ranked = StorefrontPageOrder.Rank(page);

        Assert.Equal([page[2].Id, page[1].Id, page[0].Id], ranked.Select(card => card.Id));
        Assert.Equal(page.Select(card => card.Id).Order(), ranked.Select(card => card.Id).Order());
    }

    [Fact]
    public void Equal_names_have_a_stable_id_tie_breaker()
    {
        ProductCardResponse[] page =
        [
            new() { Id = Guid.Parse("00000000-0000-0000-0000-000000000002"), Name = "Same", InStock = true },
            new() { Id = Guid.Parse("00000000-0000-0000-0000-000000000001"), Name = "Same", InStock = true }
        ];

        Assert.Equal([page[1].Id, page[0].Id], StorefrontPageOrder.Rank(page).Select(card => card.Id));
    }
}
