using OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;

namespace OrderPro.Modules.Catalog.UnitTests.Products;

public sealed class StorefrontOrderingTests
{
    private static Guid Id(int number) => Guid.Parse($"00000000-0000-0000-0000-{number:D12}");

    private static StorefrontOrderRow Row(int number, string name, decimal price) =>
        new(Id(number), name, price, 1, 1);

    [Theory]
    [InlineData(true, StorefrontOrdering.InStockGroup)]
    [InlineData(null, StorefrontOrdering.UnknownStockGroup)]
    [InlineData(false, StorefrontOrdering.OutOfStockGroup)]
    public void StockGroup_maps_nullable_in_stock_to_storefront_buckets(bool? inStock, int expected)
    {
        Assert.Equal(expected, StorefrontOrdering.StockGroup(inStock));
    }

    [Fact]
    public void StockGroup_order_puts_out_of_stock_last_and_keeps_relative_order()
    {
        (Guid Id, bool? InStock)[] cards =
        [
            (Id(1), false),
            (Id(2), true),
            (Id(3), null),
            (Id(4), false),
            (Id(5), true)
        ];

        Guid[] ordered =
        [
            .. cards
                .OrderBy(card => StorefrontOrdering.StockGroup(card.InStock))
                .Select(card => card.Id)
        ];

        Assert.Equal([Id(2), Id(5), Id(3), Id(1), Id(4)], ordered);
    }

    [Fact]
    public void Default_sort_puts_in_stock_then_unknown_then_out_of_stock_globally()
    {
        StorefrontOrderRow[] rows =
        [
            Row(1, "Banana", 100),
            Row(2, "Apple", 100),
            Row(3, "Cherry", 100),
            Row(4, "Apricot", 100),
            Row(5, "Avocado", 100)
        ];
        var groups = new Dictionary<Guid, int>
        {
            [Id(1)] = StorefrontOrdering.OutOfStockGroup,
            [Id(2)] = StorefrontOrdering.InStockGroup,
            [Id(3)] = StorefrontOrdering.OutOfStockGroup,
            [Id(4)] = StorefrontOrdering.InStockGroup
            // Id(5) intentionally missing: unknown stock stays between the two.
        };

        Guid[] ordered = StorefrontOrdering.Order(rows, groups, sortByPrice: false, sortPriceDescending: false);

        Assert.Equal([Id(2), Id(4), Id(5), Id(1), Id(3)], ordered);
    }

    [Fact]
    public void Price_sorts_apply_inside_each_stock_group_with_product_id_tie_break()
    {
        StorefrontOrderRow[] rows =
        [
            Row(1, "A", 300),
            Row(2, "B", 100),
            Row(3, "C", 200),
            Row(4, "D", 100),
            Row(5, "E", 50),
            Row(6, "F", 100)
        ];
        var groups = new Dictionary<Guid, int>
        {
            [Id(1)] = StorefrontOrdering.InStockGroup,
            [Id(2)] = StorefrontOrdering.InStockGroup,
            [Id(3)] = StorefrontOrdering.OutOfStockGroup,
            [Id(4)] = StorefrontOrdering.InStockGroup,
            [Id(5)] = StorefrontOrdering.OutOfStockGroup,
            [Id(6)] = StorefrontOrdering.OutOfStockGroup
        };

        Guid[] ascending = StorefrontOrdering.Order(rows, groups, sortByPrice: true, sortPriceDescending: false);
        Guid[] descending = StorefrontOrdering.Order(rows, groups, sortByPrice: true, sortPriceDescending: true);

        // Cheapest and most expensive products are out of stock: they must
        // still trail every in-stock product in both price directions.
        Assert.Equal([Id(2), Id(4), Id(1), Id(5), Id(6), Id(3)], ascending);
        Assert.Equal([Id(1), Id(2), Id(4), Id(3), Id(6), Id(5)], descending);
    }

    [Fact]
    public void OrderPreservingInput_keeps_relative_order_inside_stock_groups()
    {
        Guid[] input = [Id(1), Id(2), Id(3), Id(4)];
        var groups = new Dictionary<Guid, int>
        {
            [Id(1)] = StorefrontOrdering.OutOfStockGroup,
            [Id(2)] = StorefrontOrdering.InStockGroup,
            [Id(3)] = StorefrontOrdering.InStockGroup,
            [Id(4)] = StorefrontOrdering.OutOfStockGroup
        };

        Guid[] ordered = StorefrontOrdering.OrderPreservingInput(input, groups);

        Assert.Equal([Id(2), Id(3), Id(1), Id(4)], ordered);
    }
}
