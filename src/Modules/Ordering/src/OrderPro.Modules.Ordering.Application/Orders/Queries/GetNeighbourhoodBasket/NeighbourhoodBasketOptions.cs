namespace OrderPro.Modules.Ordering.Application.Orders.Queries.GetNeighbourhoodBasket;

public sealed class NeighbourhoodBasketOptions
{
    public const string SectionName = "Ordering:NeighbourhoodBasket";

    public double InitialRadiusKilometers { get; set; } = 2;
    public double ExpandedRadiusKilometers { get; set; } = 5;
    public double MaximumRadiusKilometers { get; set; } = 10;
    public int MinimumIndependentStores { get; set; } = 5;
    public int AnalysisWindowDays { get; set; } = 90;
    public int MaximumCandidateStores { get; set; } = 200;
}
