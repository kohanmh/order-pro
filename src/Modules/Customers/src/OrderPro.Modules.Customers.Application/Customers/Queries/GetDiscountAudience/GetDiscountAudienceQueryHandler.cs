using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreMethodRestrictions;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Queries.Access;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetDiscountAudience;

internal sealed class GetDiscountAudienceQueryHandler(IAccessQueryRepository repository)
    : IQueryHandler<GetDiscountAudienceQuery, DiscountAudienceResponse>
{
    public async Task<Result<DiscountAudienceResponse>> Handle(
        GetDiscountAudienceQuery request,
        CancellationToken cancellationToken)
    {
        DiscountAudienceResponse? value = await LoadAsync(
            request.UserId, request.CustomerId, request.StoreId, request.Delegated, cancellationToken);
        return value is null
            ? Result.Failure<DiscountAudienceResponse>(CustomerErrors.NotFound(request.CustomerId))
            : value;
    }

    private async Task<DiscountAudienceResponse?> LoadAsync(
        Guid userId,
        Guid customerId,
        Guid? storeId,
        bool delegated,
        CancellationToken cancellationToken)
    {
        if (userId == Guid.Empty || customerId == Guid.Empty)
        {
            return null;
        }

        DiscountCustomerRow? customer = await repository.GetDiscountCustomerAsync(customerId, cancellationToken);
        if (customer is null || customer.IsDeleted)
        {
            return null;
        }

        bool member = await repository.HasDiscountCustomerMembershipAsync(userId, customerId, cancellationToken);

        DiscountStoreRow? store = null;
        if (storeId.HasValue)
        {

            store = await repository.GetDiscountStoreAsync(storeId.Value, cancellationToken);

            DiscountGrantRow grants = await repository.GetDiscountStoreGrantsAsync(userId, customerId, storeId.Value, cancellationToken);

            if (!AssistantScopePolicy.CanAccess(
                    true,
                    customer.IsActive,
                    member || delegated,
                    store?.IsActive == true,
                    store?.CustomerId == customerId,
                    grants.Restricted,
                    grants.Assigned))
            {
                return null;
            }
        }
        else if (!customer.IsActive || !(member || delegated))
        {
            return null;
        }

        Guid[] customerCategories =
            (await repository.GetDiscountCustomerCategoryIdsAsync(customerId, cancellationToken)).ToArray();

        Guid[] storeCategories = [];
        if (storeId.HasValue)
        {

            storeCategories =
                (await repository.GetDiscountStoreCategoryIdsAsync(storeId.Value, cancellationToken)).ToArray();
        }

        string address = (store?.Address ?? customer.Address).Trim();
        string recipient = (store?.Name ?? customer.Name).Trim();
        string phone = (store?.Phone ?? customer.Phone).Trim();

        if (!storeId.HasValue)
        {
            return new DiscountAudienceResponse(
                customerId,
                null,
                customerCategories,
                storeCategories,
                null,
                null,
                address,
                recipient,
                phone,
                customer.Name,
                string.Empty,
                customer.NationalCode,
                customer.EconomicCode,
                customer.Address,
                customer.PostalCode,
                string.Empty);
        }

        IReadOnlyList<DiscountRestrictionRow> restrictionRows = await repository.GetDiscountStoreRestrictionsAsync(storeId.Value, storeCategories, cancellationToken);

        var restrictions = restrictionRows
            .Select(x => StoreMethodRestriction.Create(x.Scope, x.ScopeId, x.Kind, x.MethodId))
            .ToList();

        return new DiscountAudienceResponse(
            customerId,
            storeId,
            customerCategories,
            storeCategories,
            StoreMethodPolicy.Resolve(restrictions, storeId.Value, storeCategories, StoreMethodKind.Payment),
            StoreMethodPolicy.Resolve(restrictions, storeId.Value, storeCategories, StoreMethodKind.Delivery),
            address,
            recipient,
            phone,
            customer.Name,
            store?.Name ?? string.Empty,
            customer.NationalCode,
            customer.EconomicCode,
            customer.Address,
            customer.PostalCode,
            store?.Address ?? string.Empty);
    }
}
