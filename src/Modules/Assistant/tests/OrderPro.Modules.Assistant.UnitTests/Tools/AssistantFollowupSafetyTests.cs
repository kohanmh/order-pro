using System.Reflection;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Catalog;
using OrderPro.Modules.Assistant.Application.Abstractions.Data;
using OrderPro.Modules.Assistant.Application.Abstractions.Http;
using OrderPro.Modules.Assistant.Application.Abstractions.Safety;
using OrderPro.Modules.Assistant.Application.Abstractions.Tools;
using OrderPro.Modules.Assistant.Application.Ordering;
using OrderPro.Modules.Assistant.Application.Tools;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.UnitTests.Fakes;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;
using OrderPro.Modules.Finance.PublicApi;
using OrderPro.Modules.Ordering.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;
using MediatR;

namespace OrderPro.Modules.Assistant.UnitTests.Tools;

public sealed class AssistantFollowupSafetyTests
{
    [Fact]
    public async Task Order_placed_template_does_not_send_an_order_notice()
    {
        RecordingOutbound outbound = new();
        AssistantToolRegistry registry = CreateRegistry(outbound);
        AssistantToolScope scope = new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "token");

        Result<AssistantToolResult> result = await registry.ExecuteAsync(
            "schedule_visit_followup",
            """{"template_key":"order_placed"}""",
            scope,
            TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal(0, outbound.OrderNotices);
        Assert.Equal(0, outbound.Followups);
    }

    private static AssistantToolRegistry CreateRegistry(IAssistantOutbound outbound) =>
        new(
            Unused<ICatalogQueryApi>(),
            Unused<IPricingQueryApi>(),
            Unused<IEngagementPricingApi>(),
            Unused<ICustomerStoreAccessApi>(),
            new FakeOrderingCartApi(),
            new AssistantPurchaseHistoryCache(new FakeOrderingPurchaseHistoryApi()),
            Unused<IFinanceApi>(),
            Unused<IAssistantHttpGateway>(),
            Unused<ICustomerMemoryCommandRepository>(),
            Unused<IUnitOfWork>(),
            Unused<ISender>(),
            outbound);

    private static T Unused<T>() where T : class => DispatchProxy.Create<T, UnusedProxy>();

    private sealed class RecordingOutbound : IAssistantOutbound
    {
        public int OrderNotices { get; private set; }

        public int Followups { get; private set; }

        public Task<Result> NotifyOrderPlacedAsync(Guid userId, string ordersText, string bearer, CancellationToken cancellationToken)
        {
            OrderNotices++;
            return Task.FromResult(Result.Success());
        }

        public Task<Result> NotifyVisitFollowupAsync(Guid userId, string templateKey, string bearer, CancellationToken cancellationToken)
        {
            Followups++;
            return Task.FromResult(Result.Success());
        }
    }

#pragma warning disable CA1515
    public class UnusedProxy : DispatchProxy
#pragma warning restore CA1515
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            throw new InvalidOperationException(targetMethod?.Name);
    }
}
