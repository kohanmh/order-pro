using System.Text.Json;
using Microsoft.Extensions.Logging;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.DataImport.Domain.ImportRecords;

namespace OrderPro.Modules.DataImport.Infrastructure.Apply.Customers;

[EtlRegistrationOrder(50)]
internal sealed partial class CustomersImportApplicator(
    ICustomersImportApi customerApi,
    ILogger<CustomersImportApplicator> logger) : IImportEntityApplicator
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string EntityType => "Customers";

    public int Order => 20;

    public async Task<IReadOnlyDictionary<long, ApplyOutcome>> ApplyManyAsync(
        IReadOnlyList<ImportRecord> records,
        CancellationToken cancellationToken)
    {
        var outcomes = new Dictionary<long, ApplyOutcome>(records.Count);
        if (records.Count == 0)
        {
            return outcomes;
        }

        var prepared = new List<(long RecordId, ImportCustomersCustomerItem Item)>(records.Count);

        foreach (ImportRecord record in records)
        {
            StagedCustomer? customer = JsonSerializer.Deserialize<StagedCustomer>(record.Payload, JsonOptions);
            if (customer is null || customer.Id == Guid.Empty)
            {
                outcomes[record.Id] = ApplyOutcome.Fail("Invalid customer payload");
                continue;
            }

            if (!Guid.TryParse(record.ExternalId, out Guid externalId) || externalId != customer.Id)
            {
                outcomes[record.Id] = ApplyOutcome.Fail("ExternalId does not match customer payload id");
                continue;
            }

            if (customer.DMLTypeID is not (CustomerImportActions.Upsert
                or CustomerImportActions.Update
                or CustomerImportActions.Archive))
            {
                outcomes[record.Id] = ApplyOutcome.Fail($"Unsupported DMLTypeID {customer.DMLTypeID}");
                continue;
            }

            bool isUpsert = customer.DMLTypeID is CustomerImportActions.Upsert or CustomerImportActions.Update
                && !customer.IsDeleted;

            if (isUpsert && string.IsNullOrWhiteSpace(customer.Name))
            {
                outcomes[record.Id] = ApplyOutcome.Fail("Customer name is required");
                continue;
            }

            if (isUpsert && string.IsNullOrWhiteSpace(customer.Code))
            {
                outcomes[record.Id] = ApplyOutcome.Fail("Customer code is required");
                continue;
            }

            if (isUpsert && customer.CreditLimit < 0)
            {
                outcomes[record.Id] = ApplyOutcome.Fail("Credit limit cannot be negative");
                continue;
            }

            // Keep under Customers MutationReceipt Key max length (160).
            string idempotencyKey = $"di:{record.BatchId:N}:{customer.Id:N}:{customer.DMLTypeID}";

            prepared.Add((record.Id, new ImportCustomersCustomerItem(
                Id: customer.Id,
                Action: customer.DMLTypeID,
                IdempotencyKey: idempotencyKey,
                Code: customer.Code ?? string.Empty,
                Name: customer.Name.Trim(),
                FirstName: customer.FirstName ?? string.Empty,
                LastName: customer.LastName ?? string.Empty,
                NationalCode: customer.NationalCode ?? string.Empty,
                EconomicCode: customer.EconomicCode ?? string.Empty,
                RegistrationNumber: customer.RegistrationNumber ?? string.Empty,
                Phone: customer.Phone ?? string.Empty,
                Address: customer.Address ?? string.Empty,
                PostalCode: customer.PostalCode ?? string.Empty,
                CreditLimit: customer.CreditLimit,
                IsActive: customer.IsActive && !customer.IsDeleted,
                IsDeleted: customer.IsDeleted || customer.DMLTypeID == CustomerImportActions.Archive,
                DeletedByUserId: customer.DeletedByUserId,
                DeleteReason: customer.DeleteReason,
                OutSourceID: customer.OutSourceID ?? string.Empty,
                OutSourceStatusID: customer.OutSourceStatusID ?? string.Empty,
                OutSourceCompanyID: customer.OutSourceCompanyID)));
        }

        if (prepared.Count == 0)
        {
            return outcomes;
        }

        ImportCustomersResponse response = await customerApi.ImportCustomersAsync(
            new ImportCustomersRequest([.. prepared.Select(x => x.Item)]),
            cancellationToken);

        if (response.Results.Count != prepared.Count)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "Customer ImportCustomers returned {ResultCount} results for {ItemCount} items",
                    response.Results.Count,
                    prepared.Count);
            }

            foreach ((long recordId, _) in prepared)
            {
                outcomes.TryAdd(recordId, ApplyOutcome.Fail("Customer import result count mismatch"));
            }

            return outcomes;
        }

        for (int i = 0; i < prepared.Count; i++)
        {
            ImportCustomersCustomerItemResult itemResult = response.Results[i];
            (long recordId, _) = prepared[i];
            outcomes[recordId] = itemResult.Succeeded
                ? ApplyOutcome.Ok()
                : ApplyOutcome.Fail(itemResult.ErrorCode ?? "Customer import failed");

            if (!itemResult.Succeeded && logger.IsEnabled(LogLevel.Warning))
            {
                logger.LogWarning(
                    "Customer import failed for ImportRecord {RecordId} customer {CustomerId}: {ErrorCode}",
                    recordId,
                    itemResult.Id,
                    itemResult.ErrorCode);
            }
        }

        foreach (ImportRecord record in records)
        {
            outcomes.TryAdd(record.Id, ApplyOutcome.Fail("Apply skipped"));
        }

        return outcomes;
    }
}
