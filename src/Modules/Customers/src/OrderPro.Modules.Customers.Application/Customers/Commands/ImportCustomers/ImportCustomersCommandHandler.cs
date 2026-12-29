using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Application.Customers.Commands.Import;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.ImportCustomers;

internal sealed class ImportCustomersCommandHandler(
    ICustomerCommandRepository customerRepository,
    IDateTimeProvider dateTimeProvider,
    ICustomersUnitOfWork unitOfWork,
    ICustomersBulkImportSession importSession) : ICommandHandler<ImportCustomersCommand, ImportCustomersResult>
{
    /// <summary>
    /// Caps how many tracked writes share one SaveAsync so a single concurrency/unique
    /// failure cannot mark an entire Apply page (e.g. 5000) as failed.
    /// </summary>
    private const int SaveChunkSize = 200;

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
        var claimedCodes = new HashSet<string>(StringComparer.Ordinal);

        for (int offset = 0; offset < items.Count; offset += SaveChunkSize)
        {
            int length = Math.Min(SaveChunkSize, items.Count - offset);
            await ProcessChunkAsync(items, offset, length, results, claimedCodes, now, cancellationToken);
        }

        return new ImportCustomersResult(results);
    }

    private async Task ProcessChunkAsync(
        IReadOnlyList<ImportCustomerItem> items,
        int offset,
        int length,
        ImportCustomerItemResult[] results,
        HashSet<string> claimedCodes,
        DateTime now,
        CancellationToken cancellationToken)
    {
        using IDisposable chunkSession = importSession.BeginChunk();

        List<ImportCustomerItem> chunk = [];
        List<int> chunkIndexes = [];
        for (int i = 0; i < length; i++)
        {
            int index = offset + i;
            chunk.Add(items[index]);
            chunkIndexes.Add(index);
        }

        Guid[] ids = [.. chunk.Select(item => item.Id).Distinct()];
        string[] codes =
        [
            .. chunk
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

        Guid[] archiveIds =
        [
            .. chunk.Where(IsArchive)
                .Select(item => FindExisting(item, byId, byCode))
                .OfType<Customer>()
                .Select(customer => customer.Id)
                .Distinct()
        ];
        await customerRepository.LoadStoresForArchiveAsync(archiveIds, cancellationToken);

        var codeOwners = new Dictionary<string, Guid>(
            await customerRepository.GetCodeOwnersAsync(codes, cancellationToken),
            StringComparer.Ordinal);

        var writtenIndexes = new List<int>();
        var newlyClaimedCodes = new List<string>();

        for (int i = 0; i < chunk.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int index = chunkIndexes[i];
            ImportCustomerItem item = chunk[i];
            int claimedBefore = claimedCodes.Count;

            Result<bool> apply = IsArchive(item)
                ? ApplyArchive(item, byId, byCode, now)
                : ApplyUpsert(item, byId, byCode, codeOwners, claimedCodes, now);

            if (apply.IsFailure)
            {
                results[index] = new ImportCustomerItemResult(item.Id, false, apply.Error.Code);
                continue;
            }

            results[index] = new ImportCustomerItemResult(item.Id, true);
            if (apply.Value)
            {
                writtenIndexes.Add(index);
                if (claimedCodes.Count > claimedBefore)
                {
                    string code = item.Code.Trim().ToUpperInvariant();
                    if (code.Length > 0)
                    {
                        newlyClaimedCodes.Add(code);
                    }
                }
            }
        }

        if (writtenIndexes.Count == 0)
        {
            return;
        }

        Result saveResult = await unitOfWork.SaveWithConcurrencyAsync(
            CustomerErrors.ConcurrencyConflict,
            cancellationToken: cancellationToken);

        if (saveResult.IsSuccess)
        {
            return;
        }

        foreach (string code in newlyClaimedCodes)
        {
            claimedCodes.Remove(code);
        }

        foreach (int index in writtenIndexes)
        {
            results[index] = new ImportCustomerItemResult(
                items[index].Id,
                false,
                saveResult.Error.Code);
        }
    }

    private Result<bool> ApplyArchive(
        ImportCustomerItem item,
        Dictionary<Guid, Customer> byId,
        Dictionary<string, Customer> byCode,
        DateTime now)
    {
        Customer? customer = FindExisting(item, byId, byCode);
        if (customer is null || (customer.IsDeleted && customer.Stores.All(store => !store.IsActive)))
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
            if (IsTakenByOther(codeOwners, code, existing.Id) || claimedCodes.Contains(code))
            {
                return Result.Failure<bool>(CustomerErrors.CodeAlreadyExists(code));
            }

            // The credit check must succeed before restoring or updating this tracked customer.
            Result credit = existing.SetCreditLimit(item.CreditLimit);
            if (credit.IsFailure)
            {
                return Result.Failure<bool>(credit.Error);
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

            customerRepository.SetOriginalRowVersion(existing, existing.RowVersion);
            claimedCodes.Add(code);
            codeOwners[code] = existing.Id;
            byId[existing.Id] = existing;
            byCode[code] = existing;
            return true;
        }

        if (IsTakenByOther(codeOwners, code, item.Id) || claimedCodes.Contains(code))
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

        customerRepository.Add(customer);
        claimedCodes.Add(code);
        byId[customer.Id] = customer;
        byCode[code] = customer;
        codeOwners[code] = customer.Id;
        return true;
    }

    private static bool IsArchive(ImportCustomerItem item) =>
        item.Action == ImportCustomerActions.Archive || item.IsDeleted;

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
