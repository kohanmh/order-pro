using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using MassTransit;
using OrderPro.Modules.Finance.IntegrationEvents;
using OrderPro.Modules.Inventory.IntegrationEvents;
using OrderPro.Modules.Notification.IntegrationEvents;
using OrderPro.Modules.Ordering.IntegrationEvents;

namespace OrderPro.Modules.Ordering.Presentation.Sagas.PlaceOrder;

public sealed class PlaceOrderSaga : MassTransitStateMachine<PlaceOrderSagaState>
{
    public State InventoryReservationPending { get; private set; } = default!;
    public State InvoiceIssuancePending { get; private set; } = default!;
    public State InventoryReleasePending { get; private set; } = default!;
    public State OrderCompletionPending { get; private set; } = default!;

    public Event<OrderSubmittedIntegrationEvent> OrderSubmitted { get; private set; } = default!;
    public Event<InventoryReservedIntegrationEvent> InventoryReserved { get; private set; } = default!;
    public Event<InventoryReservationFailedIntegrationEvent> InventoryReservationFailed { get; private set; } = default!;
    public Event<InvoiceIssuedIntegrationEvent> InvoiceIssued { get; private set; } = default!;
    public Event<InvoiceIssuanceFailedIntegrationEvent> InvoiceIssuanceFailed { get; private set; } = default!;
    public Event<InventoryReleasedIntegrationEvent> InventoryReleased { get; private set; } = default!;
    public Event<OrderCompletedIntegrationEvent> OrderCompleted { get; private set; } = default!;

    // The existing Redis MassTransit saga owns typed state-machine publications. Source/version headers are set by BuildingBlocks.
    #pragma warning disable OPP012
    public PlaceOrderSaga()
    {
        InstanceState(x => x.CurrentState);
        SetCompletedWhenFinalized();

        Event(
            () => OrderSubmitted,
            x =>
            {
                x.CorrelateById(context => context.Message.OrderId);
                x.SelectId(context => context.Message.OrderId);
            });

        // Continuation events can arrive before OrderSubmitted finishes creating the Redis saga
        // instance (warm Inventory path). Fault + endpoint message retry redelivers until the
        // instance exists, instead of silently dropping and leaving the order without invoice.
        Event(
            () => InventoryReserved,
            x =>
            {
                x.CorrelateById(context => context.Message.OrderId);
                x.OnMissingInstance(m => m.Fault());
            });
        Event(
            () => InventoryReservationFailed,
            x =>
            {
                x.CorrelateById(context => context.Message.OrderId);
                x.OnMissingInstance(m => m.Fault());
            });
        Event(
            () => InvoiceIssued,
            x =>
            {
                x.CorrelateById(context => context.Message.OrderId);
                x.OnMissingInstance(m => m.Fault());
            });
        Event(
            () => InvoiceIssuanceFailed,
            x =>
            {
                x.CorrelateById(context => context.Message.OrderId);
                x.OnMissingInstance(m => m.Fault());
            });
        Event(
            () => InventoryReleased,
            x =>
            {
                x.CorrelateById(context => context.Message.OrderId);
                x.OnMissingInstance(m => m.Fault());
            });
        Event(
            () => OrderCompleted,
            x =>
            {
                x.CorrelateById(context => context.Message.OrderId);
                x.OnMissingInstance(m => m.Fault());
            });

        Initially(
            When(OrderSubmitted)
                .Then(context =>
                {
                    context.Saga.OrderId = context.Message.OrderId;
                    context.Saga.CustomerId = context.Message.CustomerId;
                    context.Saga.UserId = context.Message.UserId;
                    context.Saga.Currency = ToInvoiceCurrency(context.Message.Currency);
                    context.Saga.TotalMinorUnits = context.Message.TotalMinorUnits;
                    context.Saga.CustomerNameSnapshot = context.Message.CustomerNameSnapshot;
                    context.Saga.StoreNameSnapshot = context.Message.StoreNameSnapshot;
                    context.Saga.VendorNameSnapshot = context.Message.VendorNameSnapshot;
                    context.Saga.CustomerNationalCodeSnapshot = context.Message.CustomerNationalCodeSnapshot;
                    context.Saga.CustomerEconomicCodeSnapshot = context.Message.CustomerEconomicCodeSnapshot;
                    context.Saga.CustomerAddressSnapshot = context.Message.CustomerAddressSnapshot;
                    context.Saga.CustomerPostalCodeSnapshot = context.Message.CustomerPostalCodeSnapshot;
                    context.Saga.StoreAddressSnapshot = context.Message.StoreAddressSnapshot;
                    context.Saga.InventoryReservationMode = context.Message.InventoryReservationMode;
                    context.Saga.Lines =
                    [
                        .. (context.Message.Lines ?? []).Select(line => new PlaceOrderSagaLine
                        {
                            OrderLineId = line.OrderLineId,
                            ProductId = line.ProductId,
                            VendorBranchId = line.VendorBranchId,
                            Quantity = line.Quantity,
                            UnitPriceMinorUnits = line.UnitPriceMinorUnits,
                            DiscountMinorUnits = line.DiscountMinorUnits,
                            TaxPercent = line.TaxPercent,
                            TaxMinorUnits = line.TaxMinorUnits,
                            ProductNameSnapshot = line.ProductNameSnapshot,
                            ProductSkuSnapshot = line.ProductSkuSnapshot,
                            UnitSnapshot = line.UnitSnapshot,
                            VendorNameSnapshot = line.VendorNameSnapshot,
                            UnitCostMinorUnits = line.UnitCostMinorUnits,
                            PricingSource = line.PricingSource,
                            PricingReference = line.PricingReference
                        })
                    ];
                })
                .IfElse(
                    context => context.Message.InventoryReservationMode == 1,
                    atomic => atomic
                        .Then(context => context.Saga.InventoryReserved = true)
                        .Publish(context => CreateInvoiceIssuanceRequested(context.Saga), publish => SetOrderingSource(publish))
                        .TransitionTo(InvoiceIssuancePending),
                    legacy => legacy
                        .Publish(context =>
                            new InventoryReservationRequestedIntegrationEvent(
                                Guid.NewGuid(),
                                DateTime.UtcNow,
                                context.Saga.OrderId,
                                [.. context.Saga.Lines.Select(line => new InventoryItemRequest(
                                    line.ProductId,
                                    line.Quantity,
                                    line.OrderLineId,
                                    line.VendorBranchId))]), publish => SetOrderingSource(publish))
                        .TransitionTo(InventoryReservationPending)));

        During(
            InventoryReservationPending,
            When(InventoryReserved)
                .Then(context => context.Saga.InventoryReserved = true)
                .Publish(context => CreateInvoiceIssuanceRequested(context.Saga), publish => SetOrderingSource(publish))
                .TransitionTo(InvoiceIssuancePending),
            When(InventoryReservationFailed)
                .Publish(context =>
                    new OrderCancellationRequestedIntegrationEvent(
                        Guid.NewGuid(),
                        DateTime.UtcNow,
                        context.Message.OrderId,
                        context.Message.Reason), publish => SetOrderingSource(publish))
                .Finalize());

        During(
            InvoiceIssuancePending,
            Ignore(InventoryReserved),
            When(InvoiceIssued)
                .Then(context => context.Saga.InvoiceIssued = true)
                .Publish(context =>
                    new OrderPlacedNotificationRequestedIntegrationEvent(
                        Guid.NewGuid(),
                        DateTime.UtcNow,
                        context.Saga.OrderId,
                        context.Saga.UserId,
                        context.Saga.TotalMinorUnits,
                        context.Saga.Currency), publish => SetOrderingSource(publish))
                .Publish(context =>
                    new OrderCompletionRequestedIntegrationEvent(
                        Guid.NewGuid(),
                        DateTime.UtcNow,
                        context.Saga.OrderId), publish => SetOrderingSource(publish))
                .TransitionTo(OrderCompletionPending),
            When(InvoiceIssuanceFailed)
                .IfElse(
                    context => context.Saga.InventoryReservationMode == 1,
                    failed => failed
                        .Publish(context =>
                            new OrderCancellationRequestedIntegrationEvent(
                                Guid.NewGuid(),
                                DateTime.UtcNow,
                                context.Saga.OrderId,
                                context.Message.Reason ?? "Invoice issuance failed."), publish => SetOrderingSource(publish))
                        .Finalize(),
                    legacy => legacy
                        .Publish(context =>
                            new InventoryReleaseRequestedIntegrationEvent(
                                Guid.NewGuid(),
                                DateTime.UtcNow,
                                context.Saga.OrderId,
                                [.. context.Saga.Lines.Select(line => line.OrderLineId)]), publish => SetOrderingSource(publish))
                        .TransitionTo(InventoryReleasePending)));

        During(
            InventoryReleasePending,
            Ignore(InvoiceIssuanceFailed),
            When(InventoryReleased)
                .Publish(context =>
                    new OrderCancellationRequestedIntegrationEvent(
                        Guid.NewGuid(),
                        DateTime.UtcNow,
                        context.Saga.OrderId,
                        "Invoice issuance failed. Inventory was released."), publish => SetOrderingSource(publish))
                .Finalize());

        During(
            OrderCompletionPending,
            Ignore(InvoiceIssued),
            When(OrderCompleted)
                .Finalize());
    }

    #pragma warning restore OPP012
    private static InvoiceIssuanceRequestedIntegrationEvent CreateInvoiceIssuanceRequested(PlaceOrderSagaState saga) =>
        new(
            Guid.NewGuid(),
            DateTime.UtcNow,
            saga.OrderId,
            saga.CustomerId,
            ToInvoiceCurrency(saga.Currency),
            [.. (saga.Lines ?? []).Select(line => new InvoiceIssuanceRequestedLine(
                line.OrderLineId,
                line.ProductId,
                line.Quantity,
                line.UnitPriceMinorUnits,
                line.DiscountMinorUnits,
                line.TaxPercent,
                line.TaxMinorUnits,
                line.ProductNameSnapshot,
                line.ProductSkuSnapshot,
                line.UnitSnapshot,
                line.VendorNameSnapshot,
                line.UnitCostMinorUnits,
                line.PricingSource,
                line.PricingReference))],
            saga.CustomerNameSnapshot,
            saga.StoreNameSnapshot,
            saga.VendorNameSnapshot,
            saga.CustomerNationalCodeSnapshot,
            saga.CustomerEconomicCodeSnapshot,
            saga.CustomerAddressSnapshot,
            saga.CustomerPostalCodeSnapshot,
            saga.StoreAddressSnapshot);

    private static string ToInvoiceCurrency(string? currency)
    {
        string value = (currency ?? string.Empty).Trim();
        return value.Length == 3 ? value.ToUpperInvariant() : "IRR";
    }
    private static void SetOrderingSource<T>(PublishContext<T> context) where T : class
    {
        ModuleMessagingRoutes.SetTypedPublishSource(context, "ordering");

    }
}
