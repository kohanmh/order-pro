using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.MarketingIntel.Domain;
using OrderPro.Modules.MarketingIntel.Infrastructure.Database;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Persistence;

internal sealed class MarketingIntelRepository(MarketingIntelDbContext db) : IMarketingIntelRepository
{
    public void AddEvent(CustomerEvent customerEvent) => db.CustomerEvents.Add(customerEvent);

    public void AddConsent(ConsentRecord consent) => db.ConsentRecords.Add(consent);

    public async Task<ConsentRecord?> LatestConsentAsync(
        Guid? userId,
        string destination,
        IntelChannel channel,
        CancellationToken cancellationToken)
    {
        IQueryable<ConsentRecord> query = db.ConsentRecords.Where(item => item.Channel == channel);
        query = userId is Guid id
            ? query.Where(item => item.UserId == id)
            : query.Where(item => item.Destination == destination);
        return await query.OrderByDescending(item => item.RecordedAtUtc).FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<KillSwitch>> GetKillSwitchesAsync(CancellationToken cancellationToken) =>
        await db.KillSwitches.ToListAsync(cancellationToken);

    public Task<KillSwitch?> GetKillSwitchAsync(KillScope scope, CancellationToken cancellationToken) =>
        db.KillSwitches.FirstOrDefaultAsync(item => item.Scope == scope, cancellationToken);

    public void AddKillSwitch(KillSwitch killSwitch) => db.KillSwitches.Add(killSwitch);

    public void AddBlacklist(BlacklistEntry entry) => db.BlacklistEntries.Add(entry);

    public Task<BlacklistEntry?> GetBlacklistAsync(Guid id, CancellationToken cancellationToken) =>
        db.BlacklistEntries.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public Task<bool> IsBlacklistedAsync(Guid? userId, string destination, CancellationToken cancellationToken)
    {
        string normalized = destination.Trim();
        return db.BlacklistEntries.AnyAsync(
            item => item.IsActive && (userId != null && item.UserId == userId || normalized.Length > 0 && item.Destination == normalized),
            cancellationToken);
    }

    public void AddSegment(SegmentDefinition segment) => db.Segments.Add(segment);

    public Task<SegmentDefinition?> GetSegmentAsync(Guid id, CancellationToken cancellationToken) =>
        db.Segments.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public void AddMembership(SegmentMembership membership) => db.SegmentMemberships.Add(membership);

    public Task<bool> MembershipExistsAsync(Guid segmentId, Guid userId, CancellationToken cancellationToken) =>
        db.SegmentMemberships.AnyAsync(item => item.SegmentId == segmentId && item.UserId == userId, cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetMemberIdsAsync(Guid segmentId, CancellationToken cancellationToken) =>
        await db.SegmentMemberships.Where(item => item.SegmentId == segmentId).Select(item => item.UserId).ToListAsync(cancellationToken);

    public void AddCampaign(IntelCampaign campaign) => db.Campaigns.Add(campaign);

    public Task<IntelCampaign?> GetCampaignAsync(Guid id, CancellationToken cancellationToken) =>
        db.Campaigns.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public Task<bool> AssignmentExistsAsync(Guid campaignId, CancellationToken cancellationToken) =>
        db.CampaignAssignments.AnyAsync(item => item.CampaignId == campaignId, cancellationToken);

    public void AddAssignment(CampaignAssignment assignment) => db.CampaignAssignments.Add(assignment);

    public void AddJourney(JourneyDefinition journey) => db.Journeys.Add(journey);

    public void AddExperiment(ExperimentDefinition experiment) => db.Experiments.Add(experiment);

    public Task<CustomerScore?> GetScoreAsync(Guid userId, string scoreName, CancellationToken cancellationToken) =>
        db.CustomerScores.FirstOrDefaultAsync(item => item.UserId == userId && item.ScoreName == scoreName, cancellationToken);

    public void AddScore(CustomerScore score) => db.CustomerScores.Add(score);

    public async Task<IReadOnlyList<CustomerEvent>> ListEventsAsync(int take, CancellationToken cancellationToken) =>
        await db.CustomerEvents.OrderByDescending(item => item.OccurredAtUtc).Take(Normalize(take)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ConsentRecord>> ListConsentsAsync(int take, CancellationToken cancellationToken) =>
        await db.ConsentRecords.OrderByDescending(item => item.RecordedAtUtc).Take(Normalize(take)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<SegmentDefinition>> ListSegmentsAsync(CancellationToken cancellationToken) =>
        await db.Segments.OrderBy(item => item.Name).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<IntelCampaign>> ListCampaignsAsync(CancellationToken cancellationToken) =>
        await db.Campaigns.OrderByDescending(item => item.UpdatedAtUtc).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<BlacklistEntry>> ListBlacklistAsync(CancellationToken cancellationToken) =>
        await db.BlacklistEntries.OrderByDescending(item => item.CreatedAtUtc).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<JourneyDefinition>> ListJourneysAsync(CancellationToken cancellationToken) =>
        await db.Journeys.OrderBy(item => item.Name).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ExperimentDefinition>> ListExperimentsAsync(CancellationToken cancellationToken) =>
        await db.Experiments.OrderBy(item => item.Name).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<CustomerEvent>> ListEventsForUserAsync(Guid userId, int take, CancellationToken cancellationToken) =>
        await db.CustomerEvents.Where(item => item.UserId == userId).OrderByDescending(item => item.OccurredAtUtc).Take(Normalize(take)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ConsentRecord>> ListConsentsForUserAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.ConsentRecords.Where(item => item.UserId == userId).OrderByDescending(item => item.RecordedAtUtc).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<CustomerScore>> ListScoresForUserAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.CustomerScores.Where(item => item.UserId == userId).OrderBy(item => item.ScoreName).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> ListSegmentIdsForUserAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.SegmentMemberships.Where(item => item.UserId == userId).Select(item => item.SegmentId).ToListAsync(cancellationToken);

    private static int Normalize(int take) => take < 1 ? 50 : Math.Min(take, 200);
}
