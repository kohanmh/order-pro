using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.MarketingIntel.Domain;
using OrderPro.Modules.MarketingIntel.Infrastructure.Database;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Persistence;

internal sealed class MarketingIntelRepository(MarketingIntelDbContext db) : IMarketingIntelRepository
{
    public void AddEvent(CustomerEvent customerEvent) => db.CustomerEvents.Add(customerEvent);

    public Task<CustomerEvent?> FindEventByKeyAsync(string eventKey, CancellationToken cancellationToken) =>
        db.CustomerEvents.FirstOrDefaultAsync(
            item => item.EventKey == eventKey,
            cancellationToken);

    public void AddConsent(ConsentRecord consent) => db.ConsentRecords.Add(consent);

    public Task<ConsentRecord?> GetConsentAsync(Guid id, CancellationToken cancellationToken) =>
        db.ConsentRecords.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public void RemoveConsent(ConsentRecord consent) => db.ConsentRecords.Remove(consent);

    public async Task<ConsentRecord?> LatestConsentAsync(
        Guid? userId,
        string destination,
        IntelChannel channel,
        ConsentPurpose purpose,
        CancellationToken cancellationToken)
    {
        IQueryable<ConsentRecord> query = db.ConsentRecords.Where(item => item.Channel == channel && item.Purpose == purpose);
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

    public void RemoveBlacklist(BlacklistEntry entry) => db.BlacklistEntries.Remove(entry);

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

    public void RemoveSegment(SegmentDefinition segment)
    {
        db.SegmentMemberships.RemoveRange(
            db.SegmentMemberships.Where(item => item.SegmentId == segment.Id).ToList());
        db.Segments.Remove(segment);
    }

    public void AddMembership(SegmentMembership membership) => db.SegmentMemberships.Add(membership);

    public Task<SegmentMembership?> GetMembershipAsync(Guid id, CancellationToken cancellationToken) =>
        db.SegmentMemberships.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public void RemoveMembership(SegmentMembership membership) => db.SegmentMemberships.Remove(membership);

    public Task<bool> MembershipExistsAsync(Guid segmentId, Guid userId, CancellationToken cancellationToken) =>
        db.SegmentMemberships.AnyAsync(item => item.SegmentId == segmentId && item.UserId == userId, cancellationToken);

    public Task<bool> MembershipExistsAsync(Guid segmentId, Guid userId, Guid exceptId, CancellationToken cancellationToken) =>
        db.SegmentMemberships.AnyAsync(
            item => item.SegmentId == segmentId && item.UserId == userId && item.Id != exceptId,
            cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetMemberIdsAsync(Guid segmentId, CancellationToken cancellationToken) =>
        await db.SegmentMemberships.Where(item => item.SegmentId == segmentId).Select(item => item.UserId).ToListAsync(cancellationToken);

    public void AddCampaign(IntelCampaign campaign) => db.Campaigns.Add(campaign);

    public Task<IntelCampaign?> GetCampaignAsync(Guid id, CancellationToken cancellationToken) =>
        db.Campaigns.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public Task<bool> AssignmentExistsAsync(Guid campaignId, CancellationToken cancellationToken) =>
        db.CampaignAssignments.AnyAsync(item => item.CampaignId == campaignId, cancellationToken);

    public void AddAssignment(CampaignAssignment assignment) => db.CampaignAssignments.Add(assignment);

    public void AddJourney(JourneyDefinition journey) => db.Journeys.Add(journey);

    public Task<JourneyDefinition?> GetJourneyAsync(Guid id, CancellationToken cancellationToken) =>
        db.Journeys.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public void RemoveJourney(JourneyDefinition journey) => db.Journeys.Remove(journey);

    public void AddExperiment(ExperimentDefinition experiment) => db.Experiments.Add(experiment);

    public void RemoveExperiment(ExperimentDefinition experiment) => db.Experiments.Remove(experiment);

    public Task<CustomerScore?> GetScoreAsync(Guid userId, string scoreName, CancellationToken cancellationToken) =>
        db.CustomerScores.FirstOrDefaultAsync(item => item.UserId == userId && item.ScoreName == scoreName, cancellationToken);

    public Task<CustomerScore?> GetScoreByIdAsync(Guid id, CancellationToken cancellationToken) =>
        db.CustomerScores.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public void AddScore(CustomerScore score) => db.CustomerScores.Add(score);

    public void RemoveScore(CustomerScore score) => db.CustomerScores.Remove(score);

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

    public async Task<IReadOnlyList<CustomerScore>> ListAllScoresAsync(CancellationToken cancellationToken) =>
        await db.CustomerScores.ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<string>> ListScoreNamesAsync(CancellationToken cancellationToken) =>
        await db.CustomerScores.Select(item => item.ScoreName).Distinct().OrderBy(item => item).ToListAsync(cancellationToken);

    public void AddContentDraft(ContentDraft draft) => db.ContentDrafts.Add(draft);

    public void RemoveContentDraft(ContentDraft draft) => db.ContentDrafts.Remove(draft);

    public async Task<IReadOnlyList<ContentDraft>> ListDraftsAsync(Guid campaignId, CancellationToken cancellationToken) =>
        await db.ContentDrafts.Where(item => item.CampaignId == campaignId).OrderByDescending(item => item.CreatedAtUtc).ToListAsync(cancellationToken);

    public void AddWebhook(OutboundWebhook webhook) => db.OutboundWebhooks.Add(webhook);

    public Task<OutboundWebhook?> GetWebhookAsync(Guid id, CancellationToken cancellationToken) =>
        db.OutboundWebhooks.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public async Task<IReadOnlyList<OutboundWebhook>> ListActiveWebhooksAsync(CancellationToken cancellationToken) =>
        await db.OutboundWebhooks.Where(item => item.IsActive).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<OutboundWebhook>> ListWebhooksAsync(CancellationToken cancellationToken) =>
        await db.OutboundWebhooks.OrderBy(item => item.Name).ToListAsync(cancellationToken);

    public void AddDeliveryLog(ChannelDeliveryLog log) => db.DeliveryLogs.Add(log);

    public Task<ChannelDeliveryLog?> GetDeliveryByExternalIdAsync(string externalId, CancellationToken cancellationToken) =>
        db.DeliveryLogs.FirstOrDefaultAsync(item => item.ExternalId == externalId, cancellationToken);

    public void AddExecution(CampaignExecution execution) => db.CampaignExecutions.Add(execution);

    public Task<bool> ExecutionExistsAsync(Guid campaignId, Guid userId, CancellationToken cancellationToken) =>
        db.CampaignExecutions.AnyAsync(item => item.CampaignId == campaignId && item.UserId == userId, cancellationToken);

    public async Task<IReadOnlyList<CampaignAssignment>> ListAssignmentsAsync(Guid campaignId, CancellationToken cancellationToken) =>
        await db.CampaignAssignments.Where(item => item.CampaignId == campaignId).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<CampaignExecution>> ListPendingExecutionsAsync(CancellationToken cancellationToken) =>
        await db.CampaignExecutions.Where(item => item.Status == ExecutionStatus.Pending).ToListAsync(cancellationToken);

    public Task<CampaignExecution?> GetExecutionAsync(Guid id, CancellationToken cancellationToken) =>
        db.CampaignExecutions.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public void AddJourneyRun(JourneyRun run) => db.JourneyRuns.Add(run);

    public Task<JourneyRun?> GetJourneyRunAsync(Guid id, CancellationToken cancellationToken) =>
        db.JourneyRuns.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public void RemoveJourneyRun(JourneyRun run) => db.JourneyRuns.Remove(run);

    public async Task<IReadOnlyList<JourneyRun>> ListJourneyRunsAsync(CancellationToken cancellationToken) =>
        await db.JourneyRuns.OrderByDescending(item => item.UpdatedAtUtc).ToListAsync(cancellationToken);

    public void AddAudit(IntelAuditLog log) => db.AuditLogs.Add(log);

    public async Task<IReadOnlyList<IntelAuditLog>> ListAuditAsync(int take, CancellationToken cancellationToken) =>
        await db.AuditLogs.OrderByDescending(item => item.OccurredAtUtc).Take(Normalize(take)).ToListAsync(cancellationToken);

    public void AddFeatureSnapshot(CustomerFeatureSnapshot snapshot) => db.FeatureSnapshots.Add(snapshot);

    public Task<CustomerFeatureSnapshot?> GetFeatureSnapshotAsync(Guid id, CancellationToken cancellationToken) =>
        db.FeatureSnapshots.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public void RemoveFeatureSnapshot(CustomerFeatureSnapshot snapshot) => db.FeatureSnapshots.Remove(snapshot);

    public async Task<IReadOnlyList<CustomerFeatureSnapshot>> ListSnapshotsAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.FeatureSnapshots.Where(item => item.UserId == userId).OrderByDescending(item => item.SnapshotAtUtc).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ContentDraft>> ListAllDraftsAsync(CancellationToken cancellationToken) =>
        await db.ContentDrafts.OrderByDescending(item => item.CreatedAtUtc).Take(200).ToListAsync(cancellationToken);

    public Task<ContentDraft?> GetDraftAsync(Guid id, CancellationToken cancellationToken) =>
        db.ContentDrafts.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public async Task<IReadOnlyList<CampaignExecution>> ListExecutionsAsync(CancellationToken cancellationToken) =>
        await db.CampaignExecutions.OrderByDescending(item => item.UpdatedAtUtc).Take(200).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<CampaignAssignment>> ListAllAssignmentsAsync(CancellationToken cancellationToken) =>
        await db.CampaignAssignments.OrderByDescending(item => item.CreatedAtUtc).Take(200).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<CustomerFeatureSnapshot>> ListAllSnapshotsAsync(CancellationToken cancellationToken) =>
        await db.FeatureSnapshots.OrderByDescending(item => item.SnapshotAtUtc).Take(200).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ChannelDeliveryLog>> ListDeliveriesAsync(CancellationToken cancellationToken) =>
        await db.DeliveryLogs.OrderByDescending(item => item.UpdatedAtUtc).Take(200).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<SegmentMembership>> ListAllMembershipsAsync(CancellationToken cancellationToken) =>
        await db.SegmentMemberships.OrderByDescending(item => item.AddedAtUtc).Take(200).ToListAsync(cancellationToken);

    public Task<ExperimentDefinition?> GetExperimentAsync(Guid id, CancellationToken cancellationToken) =>
        db.Experiments.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public async Task<IReadOnlyList<CustomerRfm>> ListRfmAsync(CancellationToken cancellationToken) =>
        await db.CustomerRfms.OrderBy(item => item.CustomerId).ToListAsync(cancellationToken);

    public void ReplaceRfm(IReadOnlyList<CustomerRfm> rows)
    {
        db.CustomerRfms.RemoveRange(db.CustomerRfms.ToList());
        db.CustomerRfms.AddRange(rows);
    }

    public Task<int> CountDeliveriesAsync(Guid userId, IntelChannel channel, DateTime sinceUtc, CancellationToken cancellationToken) =>
        db.DeliveryLogs.CountAsync(
            item => item.UserId == userId && item.Channel == channel && item.CreatedAtUtc >= sinceUtc,
            cancellationToken);

    public void AddModel(ModelRegistry model) => db.ModelRegistries.Add(model);

    public Task<ModelRegistry?> GetModelAsync(Guid id, CancellationToken cancellationToken) =>
        db.ModelRegistries.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public Task<ModelRegistry?> GetModelByNameVersionAsync(string name, string version, CancellationToken cancellationToken) =>
        db.ModelRegistries.FirstOrDefaultAsync(item => item.Name == name && item.Version == version, cancellationToken);

    public void RemoveModel(ModelRegistry model) => db.ModelRegistries.Remove(model);

    public async Task<IReadOnlyList<ModelRegistry>> ListModelsAsync(CancellationToken cancellationToken) =>
        await db.ModelRegistries.OrderBy(item => item.Name).ThenBy(item => item.Version).ToListAsync(cancellationToken);

    private static int Normalize(int take) => take < 1 ? 50 : Math.Min(take, 200);
}
