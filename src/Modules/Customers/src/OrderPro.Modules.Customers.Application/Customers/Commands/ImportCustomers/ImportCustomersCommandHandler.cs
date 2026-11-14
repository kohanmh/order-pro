using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.ImportCustomers;

internal sealed class ImportCustomersCommandHandler(
    ICustomerRepository customerRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ImportCustomersCommand, ImportCustomersResult>
{
    public async Task<Result<ImportCustomersResult>> Handle(
        ImportCustomersCommand request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<ImportCustomerItem> items = request.Items;
        if (items.Count == 0)
        {
            return Result.Failure<ImportCustomersResult>(CustomerErrors.EmptySelection);
        }

        DateTime now = dateTimeProvider.UtcNow;
        var results = new ImportCustomerItemResult[items.Count];

        Guid[] ids = [.. items.Select(item => item.Id).Distinct()];
        string[] codes =
        [
            .. items
                .Select(item => item.Code.Trim().ToUpperInvariant())
                .Where(code => code.Length > 0)
                .Distinct(StringComparer.Ordinal)
        ];

        var byId = (await customerRepository.GetByIdsForUpdateAsync(ids, cancellationToken))
            .ToDictionary(x => x.Id);

        var byCode = (await customerRepository.GetByCodesForUpdateAsync(codes, cancellationToken))
            .GroupBy(x => x.Code, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        foreach (Customer customer in byCode.Values)
        {
            byId.TryAdd(customer.Id, customer);
        }

        var codeOwners = new Dictionary<string, Guid>(
            await customerRepository.GetCodeOwnersAsync(codes, cancellationToken),
            StringComparer.Ordinal);

        var claimedCodes = new HashSet<string>(StringComparer.Ordinal);
        var writtenIndexes = new List<int>();

        for (int i = 0; i < items.Count; i++)
        {
            ImportCustomerItem item = items[i];
            Result<bool> apply = item.Action == ImportCustomerActions.Archive || item.IsDeleted
                ? ApplyArchive(item, byId, byCode, now)
                : ApplyUpsert(item, byId, byCode, codeOwners, claimedCodes, now);

            if (apply.IsFailure)
            {
                results[i] = new ImportCustomerItemResult(item.Id, false, apply.Error.Code);
                continue;
            }

            results[i] = new ImportCustomerItemResult(item.Id, true);
            if (apply.Value)
            {
                writtenIndexes.Add(i);
            }
        }

        if (writtenIndexes.Count == 0)
        {
            return new ImportCustomersResult(results);
        }

        Result saveResult = await unitOfWork.SaveAsync(
            CustomerErrors.ConcurrencyConflict,
            CustomerErrors.CodeAlreadyExists(string.Empty),
            cancellationToken);

        if (saveResult.IsFailure)
        {
            foreach (int index in writtenIndexes)
            {
                results[index] = new ImportCustomerItemResult(
                    items[index].Id,
                    false,
                    saveResult.Error.Code);
            }
        }

        return new ImportCustomersResult(results);
    }

    private Result<bool> ApplyArchive(
        ImportCustomerItem item,
        Dictionary<Guid, Customer> byId,
        Dictionary<string, Customer> byCode,
        DateTime now)
    {
        Customer? customer = FindExisting(item, byId, byCode);
        if (customer is null || customer.IsDeleted)
        {
            return false;
        }

        customerRepository.SetOriginalRowVersion(customer, customer.RowVersion);
        customer.Delete(item.DeletedByUserId, item.DeleteReason, now);
        return true;
    }

    private Result<bool> ApplyUpsert(
        ImportCustomerItem item,
        Dictionary<Guid, Customer> byId,
        Dictionary<string, Customer> byCode,
        Dictionary<string, Guid> codeOwners,
        HashSet<string> claimedCodes,
        DateTime now)
    {
        string code = item.Code.Trim().ToUpperInvariant();
        if (code.Length == 0)
        {
            return Result.Failure<bool>(CustomerErrors.CodeRequired);
        }

        Customer? existing = FindExisting(item, byId, byCode);
        if (existing is not null)
        {
            if (IsTakenByOther(codeOwners, code, existing.Id) || !claimedCodes.Add(code))
            {
                return Result.Failure<bool>(CustomerErrors.CodeAlreadyExists(code));
            }

            if (existing.IsDeleted)
            {
                Result restore = existing.Restore(now);
                if (restore.IsFailure)
                {
                    return Result.Failure<bool>(restore.Error);
                }
            }

            Result profile = existing.UpdateProfile(
                item.Name,
                item.FirstName,
                item.LastName,
                item.NationalCode,
                item.EconomicCode,
                item.RegistrationNumber,
                item.Phone,
                item.Address,
                item.PostalCode,
                item.OutSourceID,
                item.OutSourceStatusID,
                item.OutSourceCompanyID,
                item.IsActive,
                now);

            if (profile.IsFailure)
            {
                return Result.Failure<bool>(profile.Error);
            }

            Result credit = existing.SetCreditLimit(item.CreditLimit);
            if (credit.IsFailure)
            {
                return Result.Failure<bool>(credit.Error);
            }

            customerRepository.SetOriginalRowVersion(existing, existing.RowVersion);
            codeOwners[code] = existing.Id;
            byId[existing.Id] = existing;
            byCode[code] = existing;
            return true;
        }

        if (IsTakenByOther(codeOwners, code, item.Id) || !claimedCodes.Add(code))
        {
            return Result.Failure<bool>(CustomerErrors.CodeAlreadyExists(code));
        }

        Result<Customer> createResult = Customer.Create(
            item.Id,
            item.Name,
            item.Code,
            item.FirstName,
            item.LastName,
            item.NationalCode,
            item.EconomicCode,
            item.RegistrationNumber,
            item.Phone,
            item.Address,
            item.PostalCode,
            item.CreditLimit,
            item.OutSourceID,
            item.OutSourceStatusID,
            item.OutSourceCompanyID,
            now);

        if (createResult.IsFailure)
        {
            return Result.Failure<bool>(createResult.Error);
        }

        Customer customer = createResult.Value;
        Result configured = customer.UpdateProfile(
            item.Name,
            item.FirstName,
            item.LastName,
            item.NationalCode,
            item.EconomicCode,
            item.RegistrationNumber,
            item.Phone,
            item.Address,
            item.PostalCode,
            item.OutSourceID,
            item.OutSourceStatusID,
            item.OutSourceCompanyID,
            item.IsActive,
            now);

        if (configured.IsFailure)
        {
            return Result.Failure<bool>(configured.Error);
        }

        customerRepository.Insert(customer);
        byId[customer.Id] = customer;
        byCode[code] = customer;
        codeOwners[code] = customer.Id;
        return true;
    }

    private static Customer? FindExisting(
        ImportCustomerItem item,
        Dictionary<Guid, Customer> byId,
        Dictionary<string, Customer> byCode)
    {
        if (byId.TryGetValue(item.Id, out Customer? byCustomerId))
        {
            return byCustomerId;
        }

        string code = item.Code.Trim().ToUpperInvariant();
        return code.Length > 0 && byCode.TryGetValue(code, out Customer? byCustomerCode)
            ? byCustomerCode
            : null;
    }

    private static bool IsTakenByOther(Dictionary<string, Guid> owners, string key, Guid selfId) =>
        owners.TryGetValue(key, out Guid ownerId) && ownerId != selfId;
}
