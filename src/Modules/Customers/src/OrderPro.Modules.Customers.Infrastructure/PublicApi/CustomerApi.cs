using MediatR;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.ImportCustomers;
using OrderPro.Modules.Customers.Application.Stores.Commands.ImportStores;
using OrderPro.Modules.Customers.Application.Stores.Commands.ImportStoreVendorBranches;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetAccessibleStores;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomerCategories;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreCategories;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendorBranchIds;
using OrderPro.Modules.Customers.Application.Stores.Queries.IsActiveStoreForCustomer;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Customers.Infrastructure.PublicApi;

internal sealed class CustomerApi(ISender sender, ILogger<CustomerApi> logger) : ICustomerApi
{
    public async Task<IReadOnlyList<Guid>> GetStoreVendorBranchIdsAsync(
        Guid storeId,
        CancellationToken cancellationToken = default)
    {
        if (storeId == Guid.Empty)
        {
            return [];
        }

        Result<IReadOnlyList<Guid>> result =
            await sender.Send(new GetStoreVendorBranchIdsQuery(storeId), cancellationToken);

        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "CustomerApi GetStoreVendorBranchIdsAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return [];
        }

        return result.Value;
    }

    public async Task<bool> IsStoreAccessibleAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        CancellationToken cancellationToken = default)
    {
        if (customerId == Guid.Empty || storeId == Guid.Empty)
        {
            return false;
        }

        if (userId == Guid.Empty)
        {
            Result<bool> ownership = await sender.Send(
                new IsActiveStoreForCustomerQuery(customerId, storeId),
                cancellationToken);
            if (ownership.IsFailure)
            {
                if (logger.IsEnabled(LogLevel.Error))
                {
                    logger.LogError(
                        "CustomerApi IsStoreAccessibleAsync failed: {ErrorCode} - {ErrorMessage}",
                        ownership.Error.Code,
                        ownership.Error.Description);
                }

                return false;
            }

            return ownership.Value;
        }

        Result<IReadOnlyList<AccessibleStoreResponse>> accessible = await sender.Send(
            new GetAccessibleStoresQuery(userId, customerId),
            cancellationToken);
        if (accessible.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "CustomerApi IsStoreAccessibleAsync failed: {ErrorCode} - {ErrorMessage}",
                    accessible.Error.Code,
                    accessible.Error.Description);
            }

            return false;
        }

        return accessible.Value.Any(store => store.Id == storeId);
    }

    public async Task<IReadOnlyList<Guid>> GetAssignedCustomerCategoryIdsAsync(
        Guid customerId,
        CancellationToken cancellationToken = default)
    {
        if (customerId == Guid.Empty)
        {
            return [];
        }

        Result<IReadOnlyList<CustomerCategoryResponse>> result = await sender.Send(
            new GetCustomerCategoriesQuery(customerId),
            cancellationToken);
        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "CustomerApi GetAssignedCustomerCategoryIdsAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return [];
        }

        return [.. result.Value.Select(item => item.Id).Where(id => id != Guid.Empty).Distinct()];
    }

    public async Task<IReadOnlyList<Guid>> GetAssignedStoreCategoryIdsAsync(
        Guid storeId,
        CancellationToken cancellationToken = default)
    {
        if (storeId == Guid.Empty)
        {
            return [];
        }

        Result<IReadOnlyList<StoreCategoryResponse>> result = await sender.Send(
            new GetStoreCategoriesQuery(storeId),
            cancellationToken);
        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "CustomerApi GetAssignedStoreCategoryIdsAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return [];
        }

        return [.. result.Value.Select(item => item.Id).Where(id => id != Guid.Empty).Distinct()];
    }

    public async Task<ImportCustomersResponse> ImportCustomersAsync(
        ImportCustomersRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Items.Count == 0)
        {
            return new ImportCustomersResponse([]);
        }

        var command = new ImportCustomersCommand(
            [.. request.Items.Select(item => new ImportCustomerItem(
                Id: item.Id,
                Action: item.Action,
                IdempotencyKey: item.IdempotencyKey,
                Code: item.Code,
                Name: item.Name,
                FirstName: item.FirstName,
                LastName: item.LastName,
                NationalCode: item.NationalCode,
                EconomicCode: item.EconomicCode,
                RegistrationNumber: item.RegistrationNumber,
                Phone: item.Phone,
                Address: item.Address,
                PostalCode: item.PostalCode,
                CreditLimit: item.CreditLimit,
                IsActive: item.IsActive,
                IsDeleted: item.IsDeleted,
                DeletedByUserId: item.DeletedByUserId,
                DeleteReason: item.DeleteReason,
                OutSourceID: item.OutSourceID,
                OutSourceStatusID: item.OutSourceStatusID,
                OutSourceCompanyID: item.OutSourceCompanyID))]);

        Result<ImportCustomersResult> result = await sender.Send(command, cancellationToken);

        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "CustomerApi ImportCustomersAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return new ImportCustomersResponse(
                [.. request.Items.Select(item => new ImportCustomersCustomerItemResult(
                    item.Id,
                    false,
                    result.Error.Code))]);
        }

        return new ImportCustomersResponse(
            [.. result.Value.Results.Select(item => new ImportCustomersCustomerItemResult(
                item.Id,
                item.Succeeded,
                item.ErrorCode))]);
    }

    public async Task<ImportStoresResponse> ImportStoresAsync(
        ImportStoresRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Items.Count == 0)
        {
            return new ImportStoresResponse([]);
        }

        var command = new ImportStoresCommand(
            [.. request.Items.Select(item => new ImportStoreItem(
                Id: item.Id,
                Action: item.Action,
                IdempotencyKey: item.IdempotencyKey,
                CustomerId: item.CustomerId,
                Name: item.Name,
                Code: item.Code,
                Phone: item.Phone,
                Fax: item.Fax,
                Address: item.Address,
                PostalCode: item.PostalCode,
                Latitude: item.Latitude,
                Longitude: item.Longitude,
                CityId: item.CityId,
                TagCode: item.TagCode,
                NfcTagGuid: item.NfcTagGuid,
                VisitQrCode: item.VisitQrCode,
                Description: item.Description,
                DiscountPercent: item.DiscountPercent,
                IsActive: item.IsActive))]);

        Result<ImportStoresResult> result = await sender.Send(command, cancellationToken);

        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "CustomerApi ImportStoresAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return new ImportStoresResponse(
                [.. request.Items.Select(item => new ImportCustomersStoreItemResult(
                    item.Id,
                    false,
                    result.Error.Code))]);
        }

        return new ImportStoresResponse(
            [.. result.Value.Results.Select(item => new ImportCustomersStoreItemResult(
                item.Id,
                item.Succeeded,
                item.ErrorCode))]);
    }

    public async Task<ImportStoreVendorBranchesResponse> ImportStoreVendorBranchesAsync(
        ImportStoreVendorBranchesRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Items.Count == 0)
        {
            return new ImportStoreVendorBranchesResponse([]);
        }

        var command = new ImportStoreVendorBranchesCommand(
            [.. request.Items.Select(item => new ImportStoreVendorBranchItem(
                Id: item.Id,
                Action: item.Action,
                IdempotencyKey: item.IdempotencyKey,
                StoreId: item.StoreId,
                VendorId: item.VendorId,
                VendorBranchId: item.VendorBranchId))]);

        Result<ImportStoreVendorBranchesResult> result = await sender.Send(command, cancellationToken);

        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "CustomerApi ImportStoreVendorBranchesAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return new ImportStoreVendorBranchesResponse(
                [.. request.Items.Select(item => new ImportCustomersStoreVendorBranchItemResult(
                    item.Id,
                    false,
                    result.Error.Code))]);
        }

        return new ImportStoreVendorBranchesResponse(
            [.. result.Value.Results.Select(item => new ImportCustomersStoreVendorBranchItemResult(
                item.Id,
                item.Succeeded,
                item.ErrorCode))]);
    }
}
