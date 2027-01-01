using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.SalesAi.PublicApi.FieldSales;

/// <summary>Visitor-scoped sales operations; response JSON preserves the mobile endpoint contract.</summary>
public interface ISalesAiFieldSalesApi
{
    Task<Result<string>> ListOpportunitiesAsync(Guid customerId, Guid storeId, CancellationToken cancellationToken);
    Task<Result<string>> CreateOpportunityAsync(SalesAiOpportunityRequest request, CancellationToken cancellationToken);
    Task<Result<string>> ListOffersAsync(Guid customerId, Guid storeId, int page, int pageSize, CancellationToken cancellationToken);
    Task<Result<string>> CreateOfferAsync(SalesAiOfferRequest request, CancellationToken cancellationToken);
    Task<Result<string>> ApplyOfferAsync(Guid id, Guid customerId, Guid storeId, string? idempotencyKey, CancellationToken cancellationToken);
    Task<Result<string>> RejectOfferAsync(Guid id, Guid customerId, Guid storeId, CancellationToken cancellationToken);
    Task<Result<string>> ListPoliciesAsync(CancellationToken cancellationToken);
    Task<Result<string>> GetVisitAsync(Guid id, Guid customerId, Guid storeId, CancellationToken cancellationToken);
    Task<Result<string>> CompleteVisitAsync(Guid id, Guid customerId, Guid storeId, CancellationToken cancellationToken);
    Task<Result<string>> PrepareVisitDraftAsync(Guid id, Guid customerId, Guid storeId, Guid? briefingId, CancellationToken cancellationToken);
    Task<Result<string>> ListBriefingsAsync(int page, int pageSize, DateOnly? day, CancellationToken cancellationToken);
    Task<Result<string>> ListVisitsAsync(Guid customerId, Guid storeId, int page, int pageSize, CancellationToken cancellationToken);
}