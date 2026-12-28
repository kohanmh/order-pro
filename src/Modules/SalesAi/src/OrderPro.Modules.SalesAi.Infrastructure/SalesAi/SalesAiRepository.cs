using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.SalesAi.Domain;
using OrderPro.Modules.SalesAi.Infrastructure.Database;

namespace OrderPro.Modules.SalesAi.Infrastructure.SalesAi;

internal sealed class SalesAiRepository(SalesAiDbContext db) : ISalesAiRepository
{
    public void AddPolicy(SalesPolicy policy) => db.Policies.Add(policy);

    public Task<SalesPolicy?> GetPolicyAsync(Guid id, CancellationToken cancellationToken) =>
        db.Policies.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public void RemovePolicy(SalesPolicy policy) => db.Policies.Remove(policy);

    public void AddOpportunity(SalesOpportunity opportunity) => db.Opportunities.Add(opportunity);

    public Task<SalesOpportunity?> GetOpportunityAsync(Guid id, CancellationToken cancellationToken) =>
        db.Opportunities.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public void RemoveOpportunity(SalesOpportunity opportunity) => db.Opportunities.Remove(opportunity);

    public void AddOffer(PersonalizedOffer offer) => db.Offers.Add(offer);

    public Task<PersonalizedOffer?> GetOfferAsync(Guid id, CancellationToken cancellationToken) =>
        db.Offers.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public void RemoveOffer(PersonalizedOffer offer)
    {
        db.OfferEvents.RemoveRange(db.OfferEvents.Where(item => item.OfferId == offer.Id));
        db.Offers.Remove(offer);
    }

    public void AddOfferEvent(PersonalizedOfferEvent offerEvent) => db.OfferEvents.Add(offerEvent);

    public Task<DailySalesBriefing?> GetBriefingAsync(Guid visitorUserId, DateOnly briefingDate, CancellationToken cancellationToken) =>
        db.Briefings.FirstOrDefaultAsync(item => item.VisitorUserId == visitorUserId && item.BriefingDate == briefingDate, cancellationToken);

    public Task<DailySalesBriefing?> GetBriefingByIdAsync(Guid id, CancellationToken cancellationToken) =>
        db.Briefings.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public async Task<IReadOnlyList<SalesOpportunity>> ListOpenOpportunitiesAsync(Guid customerId, CancellationToken cancellationToken) =>
        await db.Opportunities.Where(item => item.CustomerId == customerId && item.Status == OpportunityStatus.Open).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<SalesOpportunity>> ListOpportunitiesAsync(
        CancellationToken cancellationToken,
        Guid? customerId = null,
        Guid? storeId = null)
    {
        IQueryable<SalesOpportunity> query = db.Opportunities;
        if (customerId is Guid customer && customer != Guid.Empty)
        {
            query = query.Where(item => item.CustomerId == customer);
        }

        if (storeId is Guid store && store != Guid.Empty)
        {
            query = query.Where(item => item.StoreId == store);
        }

        return await query
            .OrderByDescending(item => item.Score)
            .ThenByDescending(item => item.DetectedAtUtc)
            .Take(200)
            .ToListAsync(cancellationToken);
    }

    public void AddBriefing(DailySalesBriefing briefing) => db.Briefings.Add(briefing);

    public void RemoveBriefing(DailySalesBriefing briefing) => db.Briefings.Remove(briefing);

    public void AddVisit(VisitSlot visit) => db.Visits.Add(visit);

    public Task<VisitSlot?> GetVisitAsync(Guid id, CancellationToken cancellationToken) =>
        db.Visits.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public void RemoveVisit(VisitSlot visit) => db.Visits.Remove(visit);

    public async Task<IReadOnlyList<VisitSlot>> ListVisitsAsync(CancellationToken cancellationToken) =>
        await db.Visits.OrderBy(item => item.StartsAtUtc).ToListAsync(cancellationToken);

    public async Task<SalesRoi> GetRoiAsync(CancellationToken cancellationToken)
    {
        int accepted = await db.Offers.CountAsync(item => item.Status == OfferStatus.Accepted, cancellationToken);
        decimal amount = await db.Offers.Where(item => item.Status == OfferStatus.Accepted).SumAsync(item => item.Amount, cancellationToken);
        return new SalesRoi(accepted, amount);
    }

    public async Task<IReadOnlyList<SalesPolicy>> ListPoliciesAsync(CancellationToken cancellationToken) =>
        await db.Policies.OrderBy(item => item.Name).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<PersonalizedOffer>> ListOffersAsync(CancellationToken cancellationToken) =>
        await db.Offers.OrderByDescending(item => item.CreatedAtUtc).Take(200).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<PersonalizedOfferEvent>> ListOfferEventsAsync(CancellationToken cancellationToken) =>
        await db.OfferEvents.OrderByDescending(item => item.OccurredAtUtc).Take(200).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<DailySalesBriefing>> ListBriefingsAsync(CancellationToken cancellationToken) =>
        await db.Briefings.OrderByDescending(item => item.BriefingDate).Take(200).ToListAsync(cancellationToken);

    public Task<int> CountOffersForCustomerOnUtcDateAsync(
        Guid customerId,
        DateTime utcDayStart,
        DateTime utcDayEnd,
        CancellationToken cancellationToken) =>
        db.Offers.CountAsync(
            item => item.CustomerId == customerId
                && item.CreatedAtUtc >= utcDayStart
                && item.CreatedAtUtc < utcDayEnd
                && item.Status != OfferStatus.Expired,
            cancellationToken);

    public void AddDecision(SalesDecision decision) => db.Decisions.Add(decision);

    public async Task<IReadOnlyList<SalesDecision>> ListDecisionsAsync(CancellationToken cancellationToken) =>
        await db.Decisions.OrderByDescending(item => item.OccurredAtUtc).Take(200).ToListAsync(cancellationToken);
}
