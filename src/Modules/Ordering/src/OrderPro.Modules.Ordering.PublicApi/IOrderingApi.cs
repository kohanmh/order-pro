namespace OrderPro.Modules.Ordering.PublicApi;

// Source-compatible bridge for existing callers; new callers depend on responsibility-specific contracts.
public interface IOrderingApi : IOrderingMethodsApi, IOrderingFulfillmentLookupApi, IOrderingVisitOrdersApi
{
}
