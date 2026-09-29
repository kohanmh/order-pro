using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.SalesAi.Domain;
using OrderPro.Modules.SalesAi.Infrastructure.Database;

namespace OrderPro.Modules.SalesAi.Infrastructure.Persistence;

internal sealed class SalesAiRepository(SalesAiDbContext db) : ISalesAiRepository
{
    public void AddPolicy(SalesPolicy policy) => db.Policies.Add(policy);

    public void AddOpportunity(SalesOpportunity opportunity) => db.Opportunities.Add(opportunity);

    public Task<SalesOpportunity?> GetOpportunityAsync(Guid id, CancellationToken cancellationToken) =>
        db.Opportunities.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public void AddOffer(PersonalizedOffer offer) => db.Offers.Add(offer);

    public Task<PersonalizedOffer?> GetOfferAsync(Guid id, CancellationToken cancellationToken) =>
        db.Offers.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public void AddOfferEvent(PersonalizedOfferEvent offerEvent) => db.OfferEvents.Add(offerEvent);

    public Task<DailySalesBriefing?> GetBriefingAsync(Guid visitorUserId, DateOnly briefingDate, CancellationToken cancellationToken) =>
        db.Briefings.FirstOrDefaultAsync(item => item.VisitorUserId == visitorUserId && item.BriefingDate == briefingDate, cancellationToken);

    public void AddBriefing(DailySalesBriefing briefing) => db.Briefings.Add(briefing);

    public void AddVisit(VisitSlot visit) => db.Visits.Add(visit);

    public Task<VisitSlot?> GetVisitAsync(Guid id, CancellationToken cancellationToken) =>
        db.Visits.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public async Task<IReadOnlyList<VisitSlot>> ListVisitsAsync(CancellationToken cancellationToken) =>
        await db.Visits.OrderBy(item => item.StartsAtUtc).ToListAsync(cancellationToken);

    public async Task<SalesRoi> GetRoiAsync(CancellationToken cancellationToken)
    {
        int accepted = await db.Offers.CountAsync(item => item.Status == OfferStatus.Accepted, cancellationToken);
        decimal amount = await db.Offers.Where(item => item.Status == OfferStatus.Accepted).SumAsync(item => item.Amount, cancellationToken);
        return new SalesRoi(accepted, amount);
    }
}
