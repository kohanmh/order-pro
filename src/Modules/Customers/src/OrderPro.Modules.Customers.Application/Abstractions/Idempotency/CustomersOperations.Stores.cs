using System.Globalization;
using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Customers.Identifiers;
using OrderPro.Modules.Customers.Application.Stores.Commands.CreateMyStore;
using OrderPro.Modules.Customers.Application.Stores.Commands.CreateStore;
using OrderPro.Modules.Customers.Application.Stores.Commands.MapStoreVendorBranch;
using OrderPro.Modules.Customers.Application.Stores.Commands.Registration;
using OrderPro.Modules.Customers.Application.Stores.Commands.UpdateStore;
using OrderPro.Modules.Customers.Domain.Stores;

namespace OrderPro.Modules.Customers.Application.Abstractions.Idempotency;

internal static partial class CustomersOperations
{
    public static (IdempotencyExecution<CustomersWriteModule, Result<Guid>> Operation, Guid[] Categories, Guid[] Payments, Guid[] Deliveries) CreateStore(CreateStoreCommand request)
    {
        Guid[] categories = IdentifierNormalizer.Normalize(request.CategoryIds);
        Guid[] payments = IdentifierNormalizer.Normalize(request.AllowedPaymentMethodIds);
        Guid[] deliveries = IdentifierNormalizer.Normalize(request.AllowedDeliveryMethodIds);
        return (IdempotencyExecution<CustomersWriteModule>.Resource(Mutation(CreateStoreName, request.IdempotencyKey,
            [
                request.CustomerId, request.Name, request.Code, request.Phone, request.Fax, request.Address, request.PostalCode,
                request.Latitude, request.Longitude, request.CityId, request.TagCode, request.NfcTagUid, request.VisitQrCode,
                request.Description, request.DiscountPercent, string.Join(',', categories), string.Join(',', payments),
                string.Join(',', deliveries), request.IsActive
            ], actor: request.ActorUserId)), categories, payments, deliveries);
    }

    public static IdempotencyExecution<CustomersWriteModule, Result<Guid>> MapStoreVendorBranch(MapStoreVendorBranchCommand request) =>
        IdempotencyExecution<CustomersWriteModule>.Resource(Mutation(MapStoreVendorBranchName, request.IdempotencyKey,
            [request.StoreId, request.VendorId, request.VendorBranchId, request.ActualBranchVendorId]));

    public static (IdempotencyExecution<CustomersWriteModule, Result> Operation, Guid[] Categories, Guid[] Payments, Guid[] Deliveries) UpdateStore(UpdateStoreCommand request)
    {
        Guid[] categories = IdentifierNormalizer.Normalize(request.CategoryIds);
        Guid[] payments = IdentifierNormalizer.Normalize(request.AllowedPaymentMethodIds);
        Guid[] deliveries = IdentifierNormalizer.Normalize(request.AllowedDeliveryMethodIds);
        return (IdempotencyExecution<CustomersWriteModule>.Receipt(Mutation(UpdateStoreName, request.IdempotencyKey,
            [
                request.Id, request.CustomerId, request.Name, request.Code, request.Phone, request.Fax, request.Address,
                request.PostalCode, request.Latitude, request.Longitude, request.CityId, request.TagCode,
                request.NfcTagUid, request.VisitQrCode, request.Description, request.DiscountPercent,
                string.Join(',', categories), string.Join(',', payments), string.Join(',', deliveries), request.IsActive, request.RowVersion
            ]), IdempotencyStorage.ResourceReceipt(), request.Id), categories, payments, deliveries);
    }

    public static StoreRegistrationDefinition PrepareStoreRegistration(CreateMyStoreCommand request) => new(request);

    public static IdempotencyExecution<CustomersWriteModule, Result> CreateMyStore(StoreRegistrationDefinition registration,
        Func<Guid, CancellationToken, Task<Result<CreateMyStoreResponse>>> read, Func<CancellationToken, Task<Result<CreateMyStoreResponse>?>> whenAvailable) =>
        IdempotencyExecution<CustomersWriteModule>.BusinessReference(
            new IdempotencyOperation<CustomersWriteModule>(CreateMyStoreName, registration.OperationId.ToString("D"), registration.Fingerprint),
            registration.OperationId, read, whenAvailable);

    public static IdempotencyExecution<CustomersWriteModule, Result> ConsumeStoreVerification(StoreRegistrationDefinition registration) =>
        IdempotencyExecution<CustomersWriteModule>.Receipt(
            new IdempotencyOperation<CustomersWriteModule>(ConsumeStoreVerificationName, registration.VerificationId.ToString("D"), registration.Fingerprint),
            IdempotencyStorage.ResourceReceipt(), registration.OperationId);
}

// The exact pre-refactor JSON property names, order and types are an explicit wire contract.
// A future command property does not participate until a compatible fingerprint definition is approved.
internal sealed class StoreRegistrationDefinition
{
    private readonly StoreRegistrationFingerprintInput input;

    public StoreRegistrationDefinition(CreateMyStoreCommand request)
    {
        input = new(request.UserId, request.CustomerId, request.OperationId, request.Name.Trim(),
            StoreRegistrationInput.NormalizeDigits(request.PostalCode), StoreRegistrationInput.NormalizeRoleCode(request.RoleCode),
            StoreRegistrationInput.NormalizePhone(request.Phone), StoreRegistrationInput.NormalizeFax(request.Fax), request.VerificationId);
        string payload = JsonSerializer.Serialize(input);
        Fingerprint = BusinessIdempotencyFingerprint.UpgradeUntaggedJson(payload);
        HistoricalFingerprint = BusinessIdempotencyFingerprint.ComputeLegacyDelimitedV1(false, CultureInfo.InvariantCulture, payload);
    }

    public Guid OperationId => input.OperationId;
    public Guid VerificationId => input.VerificationId;
    public string Phone => input.Phone;
    public string? Fax => input.Fax;
    public string? RoleCode => input.RoleCode;
    public string PostalCode => input.PostalCode;
    internal VersionedBusinessFingerprint Fingerprint { get; }
    internal string HistoricalFingerprint { get; }

    public bool MatchesFingerprint(string? persisted) =>
        Fingerprint.Matches(persisted ?? string.Empty) || BusinessIdempotencyFingerprint.MatchesExact(persisted, HistoricalFingerprint);

    public void RecordRegistration(Store store, string coverage) => store.RecordRegistration(Fingerprint.Current, coverage);

    private sealed record StoreRegistrationFingerprintInput(Guid UserId, Guid CustomerId, Guid OperationId, string Name,
        string PostalCode, string? RoleCode, string Phone, string? Fax, Guid VerificationId);
}
