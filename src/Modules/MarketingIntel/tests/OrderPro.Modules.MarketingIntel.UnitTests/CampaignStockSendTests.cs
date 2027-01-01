using OrderPro.BuildingBlocks.Domain;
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
            var handler = new ProcessCampaignExecutionsCommandHandler(store, store, store, store, store, store, store, store, store, new FixedClock(FixedNow), stock);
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

    private sealed class FakeStore : IIntelCampaignCommandRepository, ICampaignAssignmentCommandRepository, ICampaignExecutionCommandRepository, IKillSwitchCommandRepository, IBlacklistEntryCommandRepository, IConsentRecordCommandRepository, ICustomerScoreCommandRepository, IChannelDeliveryLogCommandRepository, IUnitOfWork
    {
        public List<IntelCampaign> Campaigns { get; } = [];
        public List<CampaignAssignment> Assignments { get; } = [];
        public List<CampaignExecution> Executions { get; } = [];
        public List<ConsentRecord> Consents { get; } = [];
        public List<ChannelDeliveryLog> Deliveries { get; } = [];

        public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<IReadOnlyList<IntelCampaign>> ListCampaignsAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<IntelCampaign>>(Campaigns);

        public Task<IntelCampaign?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Campaigns.FirstOrDefault(item => item.Id == id));

        public Task<IReadOnlyList<CampaignAssignment>> ListAssignmentsAsync(Guid campaignId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<CampaignAssignment>>([.. Assignments.Where(item => item.CampaignId == campaignId)]);

        public Task<bool> ExecutionExistsAsync(Guid campaignId, Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult(Executions.Any(item => item.CampaignId == campaignId && item.UserId == userId));

        public void Add(CampaignExecution execution) => Executions.Add(execution);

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

        public void Add(ChannelDeliveryLog log) => Deliveries.Add(log);

        public Task<bool> AssignmentExistsAsync(Guid campaignId, CancellationToken cancellationToken) => Task.FromResult(Assignments.Any(x => x.CampaignId == campaignId));
        public Task<KillSwitch?> GetKillSwitchAsync(KillScope scope, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<ChannelDeliveryLog?> GetDeliveryByExternalIdAsync(string externalId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<CustomerScore>> ListAllScoresAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<bool> IGenericCommandRepository<IntelCampaign, Guid>.ExistsAsync(System.Linq.Expressions.Expression<Func<IntelCampaign, bool>> predicate, CancellationToken cancellationToken) => throw new NotSupportedException();
        void IGenericCommandRepository<IntelCampaign, Guid>.Add(IntelCampaign entity) => throw new NotSupportedException();
        void IGenericCommandRepository<IntelCampaign, Guid>.Delete(IntelCampaign entity) => throw new NotSupportedException();
        Task<CampaignAssignment?> IGenericCommandRepository<CampaignAssignment, Guid>.GetByIdAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<bool> IGenericCommandRepository<CampaignAssignment, Guid>.ExistsAsync(System.Linq.Expressions.Expression<Func<CampaignAssignment, bool>> predicate, CancellationToken cancellationToken) => throw new NotSupportedException();
        void IGenericCommandRepository<CampaignAssignment, Guid>.Add(CampaignAssignment entity) => throw new NotSupportedException();
        void IGenericCommandRepository<CampaignAssignment, Guid>.Delete(CampaignAssignment entity) => throw new NotSupportedException();
        Task<CampaignExecution?> IGenericCommandRepository<CampaignExecution, Guid>.GetByIdAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<bool> IGenericCommandRepository<CampaignExecution, Guid>.ExistsAsync(System.Linq.Expressions.Expression<Func<CampaignExecution, bool>> predicate, CancellationToken cancellationToken) => throw new NotSupportedException();
        void IGenericCommandRepository<CampaignExecution, Guid>.Delete(CampaignExecution entity) => throw new NotSupportedException();
        Task<KillSwitch?> IGenericCommandRepository<KillSwitch, Guid>.GetByIdAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<bool> IGenericCommandRepository<KillSwitch, Guid>.ExistsAsync(System.Linq.Expressions.Expression<Func<KillSwitch, bool>> predicate, CancellationToken cancellationToken) => throw new NotSupportedException();
        void IGenericCommandRepository<KillSwitch, Guid>.Add(KillSwitch entity) => throw new NotSupportedException();
        void IGenericCommandRepository<KillSwitch, Guid>.Delete(KillSwitch entity) => throw new NotSupportedException();
        Task<BlacklistEntry?> IGenericCommandRepository<BlacklistEntry, Guid>.GetByIdAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<bool> IGenericCommandRepository<BlacklistEntry, Guid>.ExistsAsync(System.Linq.Expressions.Expression<Func<BlacklistEntry, bool>> predicate, CancellationToken cancellationToken) => throw new NotSupportedException();
        void IGenericCommandRepository<BlacklistEntry, Guid>.Add(BlacklistEntry entity) => throw new NotSupportedException();
        void IGenericCommandRepository<BlacklistEntry, Guid>.Delete(BlacklistEntry entity) => throw new NotSupportedException();
        Task<ConsentRecord?> IGenericCommandRepository<ConsentRecord, Guid>.GetByIdAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<bool> IGenericCommandRepository<ConsentRecord, Guid>.ExistsAsync(System.Linq.Expressions.Expression<Func<ConsentRecord, bool>> predicate, CancellationToken cancellationToken) => throw new NotSupportedException();
        void IGenericCommandRepository<ConsentRecord, Guid>.Add(ConsentRecord entity) => throw new NotSupportedException();
        void IGenericCommandRepository<ConsentRecord, Guid>.Delete(ConsentRecord entity) => throw new NotSupportedException();
        Task<CustomerScore?> IGenericCommandRepository<CustomerScore, Guid>.GetByIdAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<bool> IGenericCommandRepository<CustomerScore, Guid>.ExistsAsync(System.Linq.Expressions.Expression<Func<CustomerScore, bool>> predicate, CancellationToken cancellationToken) => throw new NotSupportedException();
        void IGenericCommandRepository<CustomerScore, Guid>.Add(CustomerScore entity) => throw new NotSupportedException();
        void IGenericCommandRepository<CustomerScore, Guid>.Delete(CustomerScore entity) => throw new NotSupportedException();
        Task<ChannelDeliveryLog?> IGenericCommandRepository<ChannelDeliveryLog, Guid>.GetByIdAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<bool> IGenericCommandRepository<ChannelDeliveryLog, Guid>.ExistsAsync(System.Linq.Expressions.Expression<Func<ChannelDeliveryLog, bool>> predicate, CancellationToken cancellationToken) => throw new NotSupportedException();
        void IGenericCommandRepository<ChannelDeliveryLog, Guid>.Delete(ChannelDeliveryLog entity) => throw new NotSupportedException();
    }
}