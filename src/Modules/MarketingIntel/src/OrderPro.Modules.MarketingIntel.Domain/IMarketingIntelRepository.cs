using OrderPro.Modules.MarketingIntel.Domain.Audit;
using OrderPro.Modules.MarketingIntel.Domain.Blacklist;
using OrderPro.Modules.MarketingIntel.Domain.Campaigns;
using OrderPro.Modules.MarketingIntel.Domain.Consents;
using OrderPro.Modules.MarketingIntel.Domain.CustomerEvents;
using OrderPro.Modules.MarketingIntel.Domain.Experiments;
using OrderPro.Modules.MarketingIntel.Domain.FeatureSnapshots;
using OrderPro.Modules.MarketingIntel.Domain.Journeys;
using OrderPro.Modules.MarketingIntel.Domain.KillSwitches;
using OrderPro.Modules.MarketingIntel.Domain.Models;
using OrderPro.Modules.MarketingIntel.Domain.Rfm;
using OrderPro.Modules.MarketingIntel.Domain.Scores;
using OrderPro.Modules.MarketingIntel.Domain.Segments;
using OrderPro.Modules.MarketingIntel.Domain.Webhooks;

namespace OrderPro.Modules.MarketingIntel.Domain;

public interface IMarketingIntelRepository
{
    void AddEvent(CustomerEvent customerEvent);
    Task<CustomerEvent?> FindEventByKeyAsync(string eventKey, CancellationToken cancellationToken);
    void AddConsent(ConsentRecord consent);
    Task<ConsentRecord?> GetConsentAsync(Guid id, CancellationToken cancellationToken);
    void RemoveConsent(ConsentRecord consent);
    Task<ConsentRecord?> LatestConsentAsync(
        Guid? userId,
        string destination,
        IntelChannel channel,
        ConsentPurpose purpose,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<KillSwitch>> GetKillSwitchesAsync(CancellationToken cancellationToken);
    Task<KillSwitch?> GetKillSwitchAsync(KillScope scope, CancellationToken cancellationToken);
    void AddKillSwitch(KillSwitch killSwitch);
    void AddBlacklist(BlacklistEntry entry);
    Task<BlacklistEntry?> GetBlacklistAsync(Guid id, CancellationToken cancellationToken);
    void RemoveBlacklist(BlacklistEntry entry);
    Task<bool> IsBlacklistedAsync(Guid? userId, string destination, CancellationToken cancellationToken);
    void AddSegment(SegmentDefinition segment);
    Task<SegmentDefinition?> GetSegmentAsync(Guid id, CancellationToken cancellationToken);
    void RemoveSegment(SegmentDefinition segment);
    void AddMembership(SegmentMembership membership);
    Task<SegmentMembership?> GetMembershipAsync(Guid id, CancellationToken cancellationToken);
    void RemoveMembership(SegmentMembership membership);
    Task<bool> MembershipExistsAsync(Guid segmentId, Guid userId, CancellationToken cancellationToken);
    Task<bool> MembershipExistsAsync(Guid segmentId, Guid userId, Guid exceptId, CancellationToken cancellationToken);
    Task<IReadOnlyList<Guid>> GetMemberIdsAsync(Guid segmentId, CancellationToken cancellationToken);
    void AddCampaign(IntelCampaign campaign);
    Task<IntelCampaign?> GetCampaignAsync(Guid id, CancellationToken cancellationToken);
    Task<bool> AssignmentExistsAsync(Guid campaignId, CancellationToken cancellationToken);
    void AddAssignment(CampaignAssignment assignment);
    void AddJourney(JourneyDefinition journey);
    Task<JourneyDefinition?> GetJourneyAsync(Guid id, CancellationToken cancellationToken);
    void RemoveJourney(JourneyDefinition journey);
    void AddExperiment(ExperimentDefinition experiment);
    Task<CustomerScore?> GetScoreAsync(Guid userId, string scoreName, CancellationToken cancellationToken);
    void AddScore(CustomerScore score);
    Task<IReadOnlyList<CustomerEvent>> ListEventsAsync(int take, CancellationToken cancellationToken);
    Task<IReadOnlyList<ConsentRecord>> ListConsentsAsync(int take, CancellationToken cancellationToken);
    Task<IReadOnlyList<SegmentDefinition>> ListSegmentsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<IntelCampaign>> ListCampaignsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<BlacklistEntry>> ListBlacklistAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<JourneyDefinition>> ListJourneysAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<ExperimentDefinition>> ListExperimentsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<CustomerEvent>> ListEventsForUserAsync(Guid userId, int take, CancellationToken cancellationToken);
    Task<IReadOnlyList<ConsentRecord>> ListConsentsForUserAsync(Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<CustomerScore>> ListScoresForUserAsync(Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<Guid>> ListSegmentIdsForUserAsync(Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<CustomerScore>> ListAllScoresAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<string>> ListScoreNamesAsync(CancellationToken cancellationToken);
    void AddContentDraft(ContentDraft draft);
    Task<IReadOnlyList<ContentDraft>> ListDraftsAsync(Guid campaignId, CancellationToken cancellationToken);
    void AddWebhook(OutboundWebhook webhook);
    Task<OutboundWebhook?> GetWebhookAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<OutboundWebhook>> ListActiveWebhooksAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<OutboundWebhook>> ListWebhooksAsync(CancellationToken cancellationToken);
    void AddDeliveryLog(ChannelDeliveryLog log);
    Task<ChannelDeliveryLog?> GetDeliveryByExternalIdAsync(string externalId, CancellationToken cancellationToken);
    void AddExecution(CampaignExecution execution);
    Task<bool> ExecutionExistsAsync(Guid campaignId, Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<CampaignAssignment>> ListAssignmentsAsync(Guid campaignId, CancellationToken cancellationToken);
    Task<IReadOnlyList<CampaignExecution>> ListPendingExecutionsAsync(CancellationToken cancellationToken);
    Task<CampaignExecution?> GetExecutionAsync(Guid id, CancellationToken cancellationToken);
    void AddJourneyRun(JourneyRun run);
    Task<JourneyRun?> GetJourneyRunAsync(Guid id, CancellationToken cancellationToken);
    void RemoveJourneyRun(JourneyRun run);
    Task<IReadOnlyList<JourneyRun>> ListJourneyRunsAsync(CancellationToken cancellationToken);
    void AddAudit(IntelAuditLog log);
    Task<IReadOnlyList<IntelAuditLog>> ListAuditAsync(int take, CancellationToken cancellationToken);
    void AddFeatureSnapshot(CustomerFeatureSnapshot snapshot);
    Task<CustomerFeatureSnapshot?> GetFeatureSnapshotAsync(Guid id, CancellationToken cancellationToken);
    void RemoveFeatureSnapshot(CustomerFeatureSnapshot snapshot);
    Task<IReadOnlyList<CustomerFeatureSnapshot>> ListSnapshotsAsync(Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<ContentDraft>> ListAllDraftsAsync(CancellationToken cancellationToken);
    Task<ContentDraft?> GetDraftAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<CampaignExecution>> ListExecutionsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<CampaignAssignment>> ListAllAssignmentsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<CustomerFeatureSnapshot>> ListAllSnapshotsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<ChannelDeliveryLog>> ListDeliveriesAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<SegmentMembership>> ListAllMembershipsAsync(CancellationToken cancellationToken);
    Task<ExperimentDefinition?> GetExperimentAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<CustomerRfm>> ListRfmAsync(CancellationToken cancellationToken);
    void ReplaceRfm(IReadOnlyList<CustomerRfm> rows);
    Task<int> CountDeliveriesAsync(Guid userId, IntelChannel channel, DateTime sinceUtc, CancellationToken cancellationToken);
    void AddModel(ModelRegistry model);
    Task<ModelRegistry?> GetModelAsync(Guid id, CancellationToken cancellationToken);
    Task<ModelRegistry?> GetModelByNameVersionAsync(string name, string version, CancellationToken cancellationToken);
    void RemoveModel(ModelRegistry model);
    Task<IReadOnlyList<ModelRegistry>> ListModelsAsync(CancellationToken cancellationToken);
}
