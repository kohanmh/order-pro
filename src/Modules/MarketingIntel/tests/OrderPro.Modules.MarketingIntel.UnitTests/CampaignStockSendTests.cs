using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Inventory;
using OrderPro.Modules.MarketingIntel.Application.Campaigns.Commands.ProcessCampaignExecutions;
using OrderPro.Modules.MarketingIntel.Domain;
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

namespace OrderPro.Modules.MarketingIntel.UnitTests;

public sealed class CampaignStockSendTests
{
    private static readonly DateTime FixedNow = new(2026, 12, 29, 8, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Unknown_stock_sends_nothing_and_does_not_consume_budget()
    {
        var harness = Harness.Create(requireStock: true, InventoryStockStatus.Unknown);

        int processed = (await harness.Handler.Handle(new ProcessCampaignExecutionsCommand(), TestContext.Current.CancellationToken)).Value;

        Assert.Equal(1, processed);
        Assert.Empty(harness.Store.Deliveries);
        Assert.Equal(0m, harness.Campaign.BudgetSpent);
        Assert.Equal(ExecutionStatus.Pending, harness.Store.Executions[0].Status);
        Assert.StartsWith("stock_unknown:", harness.Store.Executions[0].DecisionReason, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Unknown_stock_stops_after_limited_retries_without_send()
    {
        var harness = Harness.Create(requireStock: true, InventoryStockStatus.Unknown);

        await harness.Handler.Handle(new ProcessCampaignExecutionsCommand(), TestContext.Current.CancellationToken);
        await harness.Handler.Handle(new ProcessCampaignExecutionsCommand(), TestContext.Current.CancellationToken);
        await harness.Handler.Handle(new ProcessCampaignExecutionsCommand(), TestContext.Current.CancellationToken);
        int calls = harness.Stock.Calls;
        await harness.Handler.Handle(new ProcessCampaignExecutionsCommand(), TestContext.Current.CancellationToken);

        Assert.Empty(harness.Store.Deliveries);
        Assert.Equal(0m, harness.Campaign.BudgetSpent);
        Assert.Equal(ExecutionStatus.Failed, harness.Store.Executions[0].Status);
        Assert.Equal("stock_unverified", harness.Store.Executions[0].DecisionReason);
        Assert.Equal(calls, harness.Stock.Calls);
    }

    [Fact]
    public async Task Recovered_stock_sends_at_most_once()
    {
        var harness = Harness.Create(requireStock: true, InventoryStockStatus.Unknown);
        await harness.Handler.Handle(new ProcessCampaignExecutionsCommand(), TestContext.Current.CancellationToken);
        harness.Stock.Status = InventoryStockStatus.Confirmed;

        await harness.Handler.Handle(new ProcessCampaignExecutionsCommand(), TestContext.Current.CancellationToken);
        await harness.Handler.Handle(new ProcessCampaignExecutionsCommand(), TestContext.Current.CancellationToken);

        Assert.Single(harness.Store.Deliveries);
        Assert.Equal(ExecutionStatus.Sent, harness.Store.Executions[0].Status);
        Assert.Equal(1m, harness.Campaign.BudgetSpent);
    }

    [Fact]
    public async Task Campaign_without_stock_condition_keeps_previous_send_behavior()
    {
        var harness = Harness.Create(requireStock: false, InventoryStockStatus.Unknown);

        await harness.Handler.Handle(new ProcessCampaignExecutionsCommand(), TestContext.Current.CancellationToken);

        Assert.Equal(0, harness.Stock.Calls);
        Assert.Single(harness.Store.Deliveries);
        Assert.Equal(ExecutionStatus.Sent, harness.Store.Executions[0].Status);
    }

    [Fact]
    public async Task Unauthorized_stock_is_not_retried_and_sends_nothing()
    {
        var harness = Harness.Create(requireStock: true, InventoryStockStatus.Unauthorized);

        await harness.Handler.Handle(new ProcessCampaignExecutionsCommand(), TestContext.Current.CancellationToken);
        int calls = harness.Stock.Calls;
        await harness.Handler.Handle(new ProcessCampaignExecutionsCommand(), TestContext.Current.CancellationToken);

        Assert.Equal(calls, harness.Stock.Calls);
        Assert.Empty(harness.Store.Deliveries);
        Assert.Equal(ExecutionStatus.Failed, harness.Store.Executions[0].Status);
        Assert.Equal("stock_unauthorized", harness.Store.Executions[0].DecisionReason);
        Assert.Equal(0m, harness.Campaign.BudgetSpent);
    }

    [Fact]
    public async Task Zero_stock_skips_without_send()
    {
        var harness = Harness.Create(requireStock: true, InventoryStockStatus.Insufficient);

        await harness.Handler.Handle(new ProcessCampaignExecutionsCommand(), TestContext.Current.CancellationToken);

        Assert.Empty(harness.Store.Deliveries);
        Assert.Equal(ExecutionStatus.Skipped, harness.Store.Executions[0].Status);
        Assert.Equal(CampaignSendGates.OutOfStock, harness.Store.Executions[0].SkipReason);
    }

    [Fact]
    public async Task Equivalent_audience_requests_are_batched_and_rechecked_before_send()
    {
        var harness = Harness.Create(requireStock: true, InventoryStockStatus.Confirmed, audienceCount: 3);

        await harness.Handler.Handle(new ProcessCampaignExecutionsCommand(), TestContext.Current.CancellationToken);

        Assert.Equal(2, harness.Stock.Calls);
        Assert.Equal(3, harness.Store.Deliveries.Count);
    }

    [Fact]
    public async Task Send_time_recheck_blocks_send_when_stock_becomes_unknown()
    {
        var harness = Harness.Create(requireStock: true, InventoryStockStatus.Confirmed);
        harness.Stock.NextStatus = InventoryStockStatus.Unknown;

        await harness.Handler.Handle(new ProcessCampaignExecutionsCommand(), TestContext.Current.CancellationToken);

        Assert.Empty(harness.Store.Deliveries);
        Assert.Equal(ExecutionStatus.Pending, harness.Store.Executions[0].Status);
        Assert.Equal(0m, harness.Campaign.BudgetSpent);
    }

    private sealed class Harness
    {
        public required FakeStore Store { get; init; }
        public required FakeStock Stock { get; init; }
        public required IntelCampaign Campaign { get; init; }
        public required ProcessCampaignExecutionsCommandHandler Handler { get; init; }

        public static Harness Create(bool requireStock, InventoryStockStatus status, int audienceCount = 1)
        {
            var productId = Guid.NewGuid();
            IntelCampaign campaign = IntelCampaign.Create(
                "Promo",
                "winback",
                IntelChannel.Sms,
                null,
                0m,
                0m,
                2,
                72,
                "hello",
                "body",
                null,
                null,
                Guid.NewGuid(),
                FixedNow,
                budgetLimit: 10m,
                costPerMessage: 1m,
                requireInStockProductId: requireStock ? productId : null).Value;
            Assert.True(campaign.Submit(FixedNow).IsSuccess);
            Assert.True(campaign.Approve(Guid.NewGuid(), FixedNow).IsSuccess);
            Assert.True(campaign.Launch(FixedNow, false).IsSuccess);

            var store = new FakeStore();
            store.Campaigns.Add(campaign);
            for (int i = 0; i < audienceCount; i++)
            {
                var userId = Guid.NewGuid();
                store.Assignments.Add(CampaignAssignment.Create(campaign.Id, userId, AssignmentVariant.Treatment, ContentVariant.A, FixedNow, Guid.NewGuid()));
                store.Consents.Add(ConsentRecord.Record(userId, null, IntelChannel.Sms, ConsentDecision.Granted, FixedNow));
            }

            var stock = new FakeStock(status);
            var handler = new ProcessCampaignExecutionsCommandHandler(store, store, new FixedClock(FixedNow), stock);
            return new Harness { Store = store, Stock = stock, Campaign = campaign, Handler = handler };
        }
    }

    private sealed class FixedClock(DateTime utcNow) : IDateTimeProvider
    {
        public DateTime UtcNow { get; } = utcNow;
        public DateTime Now => UtcNow;
    }

    private sealed class FakeStock(InventoryStockStatus status) : IInventoryStockClient
    {
        public InventoryStockStatus Status { get; set; } = status;
        public InventoryStockStatus? NextStatus { get; set; }
        public int Calls { get; private set; }

        public Task<InventoryStockCheck> CheckAsync(Guid? productId, CancellationToken cancellationToken)
        {
            Calls++;
            InventoryStockStatus current = Status;
            if (NextStatus is InventoryStockStatus next)
            {
                Status = next;
                NextStatus = null;
            }

            string reason = current switch
            {
                InventoryStockStatus.Confirmed => "stock_confirmed",
                InventoryStockStatus.Insufficient => "out_of_stock",
                InventoryStockStatus.Unauthorized => "stock_unauthorized",
                _ => "stock_lookup_failed"
            };
            return Task.FromResult(new InventoryStockCheck(current, reason));
        }
    }

    private sealed class FakeStore : IMarketingIntelRepository, IUnitOfWork
    {
        public List<IntelCampaign> Campaigns { get; } = [];
        public List<CampaignAssignment> Assignments { get; } = [];
        public List<CampaignExecution> Executions { get; } = [];
        public List<ConsentRecord> Consents { get; } = [];
        public List<ChannelDeliveryLog> Deliveries { get; } = [];

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(0);

        public Task<IReadOnlyList<IntelCampaign>> ListCampaignsAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<IntelCampaign>>(Campaigns);

        public Task<IntelCampaign?> GetCampaignAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(Campaigns.FirstOrDefault(item => item.Id == id));

        public Task<IReadOnlyList<CampaignAssignment>> ListAssignmentsAsync(Guid campaignId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<CampaignAssignment>>([.. Assignments.Where(item => item.CampaignId == campaignId)]);

        public Task<bool> ExecutionExistsAsync(Guid campaignId, Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult(Executions.Any(item => item.CampaignId == campaignId && item.UserId == userId));

        public void AddExecution(CampaignExecution execution) => Executions.Add(execution);

        public Task<IReadOnlyList<CampaignExecution>> ListPendingExecutionsAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<CampaignExecution>>([.. Executions.Where(item => item.Status == ExecutionStatus.Pending)]);

        public Task<IReadOnlyList<KillSwitch>> GetKillSwitchesAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<KillSwitch>>([]);

        public Task<bool> IsBlacklistedAsync(Guid? userId, string destination, CancellationToken cancellationToken) =>
            Task.FromResult(false);

        public Task<ConsentRecord?> LatestConsentAsync(Guid? userId, string destination, IntelChannel channel, ConsentPurpose purpose, CancellationToken cancellationToken) =>
            Task.FromResult(Consents.LastOrDefault(item => item.UserId == userId && item.Channel == channel && item.Purpose == purpose));

        public Task<CustomerScore?> GetScoreAsync(Guid userId, string scoreName, CancellationToken cancellationToken) =>
            Task.FromResult<CustomerScore?>(null);

        public Task<int> CountDeliveriesAsync(Guid userId, IntelChannel channel, DateTime sinceUtc, CancellationToken cancellationToken) =>
            Task.FromResult(Deliveries.Count(item => item.UserId == userId && item.Channel == channel && item.CreatedAtUtc >= sinceUtc));

        public void AddDeliveryLog(ChannelDeliveryLog log) => Deliveries.Add(log);

        public void AddEvent(CustomerEvent customerEvent) => throw new NotSupportedException();
        public Task<CustomerEvent?> FindEventByKeyAsync(string eventKey, CancellationToken cancellationToken) => throw new NotSupportedException();
        public void AddConsent(ConsentRecord consent) => throw new NotSupportedException();
        public Task<ConsentRecord?> GetConsentAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public void RemoveConsent(ConsentRecord consent) => throw new NotSupportedException();
        public Task<KillSwitch?> GetKillSwitchAsync(KillScope scope, CancellationToken cancellationToken) => throw new NotSupportedException();
        public void AddKillSwitch(KillSwitch killSwitch) => throw new NotSupportedException();
        public void AddBlacklist(BlacklistEntry entry) => throw new NotSupportedException();
        public Task<BlacklistEntry?> GetBlacklistAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public void RemoveBlacklist(BlacklistEntry entry) => throw new NotSupportedException();
        public void AddSegment(SegmentDefinition segment) => throw new NotSupportedException();
        public Task<SegmentDefinition?> GetSegmentAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public void RemoveSegment(SegmentDefinition segment) => throw new NotSupportedException();
        public void AddMembership(SegmentMembership membership) => throw new NotSupportedException();
        public Task<SegmentMembership?> GetMembershipAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public void RemoveMembership(SegmentMembership membership) => throw new NotSupportedException();
        public Task<bool> MembershipExistsAsync(Guid segmentId, Guid userId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<bool> MembershipExistsAsync(Guid segmentId, Guid userId, Guid exceptId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<Guid>> GetMemberIdsAsync(Guid segmentId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public void AddCampaign(IntelCampaign campaign) => throw new NotSupportedException();
        public Task<bool> AssignmentExistsAsync(Guid campaignId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public void AddAssignment(CampaignAssignment assignment) => throw new NotSupportedException();
        public void AddJourney(JourneyDefinition journey) => throw new NotSupportedException();
        public Task<JourneyDefinition?> GetJourneyAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public void RemoveJourney(JourneyDefinition journey) => throw new NotSupportedException();
        public void AddExperiment(ExperimentDefinition experiment) => throw new NotSupportedException();
        public void RemoveExperiment(ExperimentDefinition experiment) => throw new NotSupportedException();
        public Task<CustomerScore?> GetScoreByIdAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public void AddScore(CustomerScore score) => throw new NotSupportedException();
        public void RemoveScore(CustomerScore score) => throw new NotSupportedException();
        public Task<IReadOnlyList<CustomerEvent>> ListEventsAsync(int take, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<ConsentRecord>> ListConsentsAsync(int take, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<SegmentDefinition>> ListSegmentsAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<BlacklistEntry>> ListBlacklistAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<JourneyDefinition>> ListJourneysAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<ExperimentDefinition>> ListExperimentsAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<CustomerEvent>> ListEventsForUserAsync(Guid userId, int take, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<ConsentRecord>> ListConsentsForUserAsync(Guid userId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<CustomerScore>> ListScoresForUserAsync(Guid userId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<Guid>> ListSegmentIdsForUserAsync(Guid userId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<CustomerScore>> ListAllScoresAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<string>> ListScoreNamesAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public void AddContentDraft(ContentDraft draft) => throw new NotSupportedException();
        public void RemoveContentDraft(ContentDraft draft) => throw new NotSupportedException();
        public Task<IReadOnlyList<ContentDraft>> ListDraftsAsync(Guid campaignId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public void AddWebhook(OutboundWebhook webhook) => throw new NotSupportedException();
        public Task<OutboundWebhook?> GetWebhookAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<OutboundWebhook>> ListActiveWebhooksAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<OutboundWebhook>> ListWebhooksAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<ChannelDeliveryLog?> GetDeliveryByExternalIdAsync(string externalId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<CampaignExecution?> GetExecutionAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public void AddJourneyRun(JourneyRun run) => throw new NotSupportedException();
        public Task<JourneyRun?> GetJourneyRunAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public void RemoveJourneyRun(JourneyRun run) => throw new NotSupportedException();
        public Task<IReadOnlyList<JourneyRun>> ListJourneyRunsAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public void AddAudit(IntelAuditLog log) => throw new NotSupportedException();
        public Task<IReadOnlyList<IntelAuditLog>> ListAuditAsync(int take, CancellationToken cancellationToken) => throw new NotSupportedException();
        public void AddFeatureSnapshot(CustomerFeatureSnapshot snapshot) => throw new NotSupportedException();
        public Task<CustomerFeatureSnapshot?> GetFeatureSnapshotAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public void RemoveFeatureSnapshot(CustomerFeatureSnapshot snapshot) => throw new NotSupportedException();
        public Task<IReadOnlyList<CustomerFeatureSnapshot>> ListSnapshotsAsync(Guid userId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<ContentDraft>> ListAllDraftsAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<ContentDraft?> GetDraftAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<CampaignExecution>> ListExecutionsAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<CampaignAssignment>> ListAllAssignmentsAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<CustomerFeatureSnapshot>> ListAllSnapshotsAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<ChannelDeliveryLog>> ListDeliveriesAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<SegmentMembership>> ListAllMembershipsAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<ExperimentDefinition?> GetExperimentAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<CustomerRfm>> ListRfmAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public void ReplaceRfm(IReadOnlyList<CustomerRfm> rows) => throw new NotSupportedException();
        public void AddModel(ModelRegistry model) => throw new NotSupportedException();
        public Task<ModelRegistry?> GetModelAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<ModelRegistry?> GetModelByNameVersionAsync(string name, string version, CancellationToken cancellationToken) => throw new NotSupportedException();
        public void RemoveModel(ModelRegistry model) => throw new NotSupportedException();
        public Task<IReadOnlyList<ModelRegistry>> ListModelsAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}