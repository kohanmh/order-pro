using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Customers.Commands.ImportCustomers;
using OrderPro.Modules.Customers.Application.Stores.Commands.ImportStores;
using OrderPro.Modules.Customers.Application.Stores.Commands.ImportStoreVendorBranches;

namespace OrderPro.Modules.Customers.Application.Abstractions.Idempotency;

internal static partial class CustomersOperations
{
    // New per-item identities: no historical receipt existed for imports. Preserve the
    // source-supplied key, stable operation name and all request fields except the key.
    public static IdempotencyExecution<CustomersWriteModule, Result> ImportCustomer(ImportCustomerItem item) =>
        ImportItem("customers.import-customer", item.IdempotencyKey,
            [item.Id, item.Action, item.Code, item.Name, item.FirstName, item.LastName, item.NationalCode,
                item.EconomicCode, item.RegistrationNumber, item.Phone, item.Address, item.PostalCode, item.CreditLimit,
                item.IsActive, item.IsDeleted, item.DeletedByUserId, item.DeleteReason, item.OutSourceID,
                item.OutSourceStatusID, item.OutSourceCompanyID]);

    public static IdempotencyExecution<CustomersWriteModule, Result> ImportStore(ImportStoreItem item) =>
        ImportItem("customers.import-store", item.IdempotencyKey,
            [item.Id, item.Action, item.CustomerId, item.Name, item.Code, item.Phone, item.Fax, item.Address,
                item.PostalCode, item.Latitude, item.Longitude, item.CityId, item.TagCode, item.NfcTagGuid,
                item.VisitQrCode, item.Description, item.DiscountPercent, item.IsActive]);

    public static IdempotencyExecution<CustomersWriteModule, Result> ImportStoreVendorBranch(ImportStoreVendorBranchItem item) =>
        ImportItem("customers.import-store-vendor-branch", item.IdempotencyKey,
            [item.Id, item.Action, item.StoreId, item.VendorId, item.VendorBranchId]);

    private static IdempotencyExecution<CustomersWriteModule, Result> ImportItem(string operation, string key, object?[] fields) =>
        IdempotencyExecution<CustomersWriteModule>.Receipt(
            new IdempotencyOperation<CustomersWriteModule>(operation, key, BusinessIdempotencyFingerprint.ComputeVersion2(fields)),
            IdempotencyStorage.NoResponse());
}
