using OrderPro.Modules.SalesAi.Domain.Briefings;
using OrderPro.Modules.SalesAi.Domain.Decisions;
using OrderPro.Modules.SalesAi.Domain.Offers;
using OrderPro.Modules.SalesAi.Domain.Opportunities;
using OrderPro.Modules.SalesAi.Domain.Policies;
using OrderPro.Modules.SalesAi.Domain.Roi;
using OrderPro.Modules.SalesAi.Domain.Visits;

namespace OrderPro.Modules.SalesAi.Domain;

public interface ISalesAiRepository
{
    void AddPolicy(SalesPolicy policy);
    Task<SalesPolicy?> GetPolicyAsync(Guid id, CancellationToken cancellationToken);
    void RemovePolicy(SalesPolicy policy);
    void AddOpportunity(SalesOpportunity opportunity);
    Task<SalesOpportunity?> GetOpportunityAsync(Guid id, CancellationToken cancellationToken);
    void RemoveOpportunity(SalesOpportunity opportunity);
    void AddOffer(PersonalizedOffer offer);
    Task<PersonalizedOffer?> GetOfferAsync(Guid id, CancellationToken cancellationToken);
    void RemoveOffer(PersonalizedOffer offer);
    void AddOfferEvent(PersonalizedOfferEvent offerEvent);
    Task<DailySalesBriefing?> GetBriefingAsync(Guid visitorUserId, DateOnly briefingDate, CancellationToken cancellationToken);
    void AddBriefing(DailySalesBriefing briefing);
    void AddVisit(VisitSlot visit);
    Task<VisitSlot?> GetVisitAsync(Guid id, CancellationToken cancellationToken);
    void RemoveVisit(VisitSlot visit);
    Task<IReadOnlyList<VisitSlot>> ListVisitsAsync(CancellationToken cancellationToken);
    Task<DailySalesBriefing?> GetBriefingByIdAsync(Guid id, CancellationToken cancellationToken);
    void RemoveBriefing(DailySalesBriefing briefing);
    Task<IReadOnlyList<SalesOpportunity>> ListOpenOpportunitiesAsync(Guid customerId, CancellationToken cancellationToken);
    Task<IReadOnlyList<SalesOpportunity>> ListOpportunitiesAsync(
        CancellationToken cancellationToken,
        Guid? customerId = null,
        Guid? storeId = null);
    Task<SalesRoi> GetRoiAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<SalesPolicy>> ListPoliciesAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<PersonalizedOffer>> ListOffersAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<PersonalizedOfferEvent>> ListOfferEventsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<DailySalesBriefing>> ListBriefingsAsync(CancellationToken cancellationToken);
    Task<int> CountOffersForCustomerOnUtcDateAsync(Guid customerId, DateTime utcDayStart, DateTime utcDayEnd, CancellationToken cancellationToken);
    void AddDecision(SalesDecision decision);
    Task<IReadOnlyList<SalesDecision>> ListDecisionsAsync(CancellationToken cancellationToken);
}
