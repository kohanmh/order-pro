namespace OrderPro.Modules.SalesAi.Domain.Briefings;

public sealed class DailySalesBriefingDetails
{
    public Guid? CreatedBy { get; init; }
    public string? Title { get; init; }
    public string? Notes { get; init; }
    public decimal? RevenueTarget { get; init; }
    public decimal? MaxDiscountPercent { get; init; }
    public string? PushBrandsJson { get; init; }
    public string? PushProductIdsJson { get; init; }
    public string? MandatoryProductIdsJson { get; init; }
    public string? PromoOfWeek { get; init; }
    public string? PriorityCustomerIdsJson { get; init; }
    public string? PriorityStoreIdsJson { get; init; }
    public bool? IsPublished { get; init; }
}
