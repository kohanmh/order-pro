using OrderPro.Modules.Customers.Application.Customers.Queries.Access;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomersByIds;
using MediatR;
using Microsoft.Extensions.Logging.Abstractions;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.ImportCustomers;
using OrderPro.Modules.Customers.Application.PublicApi;
using OrderPro.Modules.Customers.Application.Stores.Commands.ImportStores;
using OrderPro.Modules.Customers.Application.Stores.Commands.ImportStoreVendorBranches;
using OrderPro.Modules.Customers.PublicApi;
using DomainStatus = OrderPro.Modules.Customers.Domain.VendorBranchAccessRequests.VendorBranchAccessRequestStatus;

namespace OrderPro.Modules.Customers.UnitTests;

public sealed class PublicApiFacadeTests
{
    [Fact]
    public async Task Caller_directory_rejects_missing_identity_before_dispatch()
    {
        var sender = new RecordingSender();
        var api = new CustomerApi(sender, NullLogger<CustomerApi>.Instance, null!);
        var id = Guid.NewGuid();
        CancellationToken token = TestContext.Current.CancellationToken;
        Assert.Empty(await api.GetScopedCustomerNamesAsync([id], token));
        Assert.Empty(await api.GetScopedStoreNamesAsync([id], token));
        Assert.False(await api.CanCurrentUserAccessStoreAsync(id, id, token));
        Assert.Null(await api.GetDirectoryCustomerAsync(id, token));
        Assert.Empty((await api.ListDirectoryStoresAsync(1, 10, id, "", token)).Items);
        Assert.True((await api.ResolveCampaignUsersAsync([id], [], token)).IsFailure);
        Assert.Null(sender.Request);
    }

    [Fact]
    public async Task Member_lookup_dispatches_authenticated_subject_and_admin_reads_require_permission()
    {
        var sender = new RecordingSender();
        var id = Guid.NewGuid();
        var api = new CustomerApi(sender, NullLogger<CustomerApi>.Instance, null!, new Member(id));
        CancellationToken token = TestContext.Current.CancellationToken;
        Assert.Empty(await api.GetAuthorizedCustomerCategoryNamesAsync([id], token));
        Assert.Null(await api.GetDirectoryStoreAsync(id, token));
        Assert.Null(sender.Request);
        Assert.Equal("Member customer", (await api.GetScopedCustomerNamesAsync([id], token))[id]);
        Assert.Equal(id, Assert.IsType<GetCustomersByIdsQuery>(sender.Request).CallerId);
    }

    private sealed record Member(Guid Id) : ICustomerCaller
    {
        public Guid? Subject => Id;
        public bool HasPermission(string permission) => false;
    }

    [Theory]
    [InlineData(DomainStatus.Pending, VendorBranchAccessRequestStatus.Pending)]
    [InlineData(DomainStatus.Approved, VendorBranchAccessRequestStatus.Approved)]
    [InlineData(DomainStatus.Rejected, VendorBranchAccessRequestStatus.Rejected)]
    [InlineData(DomainStatus.Cancelled, VendorBranchAccessRequestStatus.Cancelled)]
    [InlineData(null, null)]
    public void Maps_vendor_branch_access_status_explicitly(DomainStatus? domain, VendorBranchAccessRequestStatus? contract) =>
        Assert.Equal(contract, CustomerApi.MapStatus(domain).Value);

    [Fact]
    public void An_unknown_status_is_a_failure_in_the_typed_contract() =>
        Assert.Equal("Customers.UnknownVendorBranchAccessRequestStatus", CustomerApi.MapStatus((DomainStatus)999).Error.Code);

    [Theory]
    [InlineData(CustomerImportActions.Upsert, StoreImportActions.Upsert, StoreVendorBranchImportActions.Upsert,
        ImportCustomerActions.Upsert, ImportStoreActions.Upsert, ImportStoreVendorBranchActions.Upsert)]
    [InlineData(CustomerImportActions.Update, StoreImportActions.Update, StoreVendorBranchImportActions.Update,
        ImportCustomerActions.Update, ImportStoreActions.Update, ImportStoreVendorBranchActions.Update)]
    [InlineData(CustomerImportActions.Archive, StoreImportActions.Archive, StoreVendorBranchImportActions.Archive,
        ImportCustomerActions.Archive, ImportStoreActions.Archive, ImportStoreVendorBranchActions.Archive)]
    [InlineData(999, 999, 999, int.MinValue, int.MinValue, int.MinValue)]
    public async Task Maps_import_actions_and_preserves_legacy_batch_failure(
        int customerAction, int storeAction, int branchAction,
        int expectedCustomerAction, int expectedStoreAction, int expectedBranchAction)
    {
        var sender = new RecordingSender();
        var api = new CustomerApi(sender, NullLogger<CustomerApi>.Instance, null!);
        var id = Guid.NewGuid();
        var customers = new ImportCustomersRequest([new(id, customerAction, "key", "code", "Customer")]);
        var stores = new ImportStoresRequest([new(id, storeAction, "key", id, "Store", "code")]);
        var branches = new ImportStoreVendorBranchesRequest([new(id, branchAction, "key", id, id, id)]);
        CancellationToken ct = TestContext.Current.CancellationToken;

        Result<ImportCustomersResponse> customer = await api.ApplyCustomersImportAsync(customers, ct);
        Assert.Equal(expectedCustomerAction, Assert.Single(Assert.IsType<ImportCustomersCommand>(sender.Request).Items).Action);
        Assert.Equal(RecordingSender.Problem, customer.Error);
        Result<ImportStoresResponse> store = await api.ApplyStoresImportAsync(stores, ct);
        Assert.Equal(expectedStoreAction, Assert.Single(Assert.IsType<ImportStoresCommand>(sender.Request).Items).Action);
        Assert.Equal(RecordingSender.Problem, store.Error);
        Result<ImportStoreVendorBranchesResponse> branch = await api.ApplyStoreVendorBranchesImportAsync(branches, ct);
        Assert.Equal(expectedBranchAction, Assert.Single(Assert.IsType<ImportStoreVendorBranchesCommand>(sender.Request).Items).Action);
        Assert.Equal(RecordingSender.Problem, branch.Error);

        Assert.Equal(new(id, false, RecordingSender.Problem.Code), Assert.Single((await api.ImportCustomersAsync(customers, ct)).Results));
        Assert.Equal(new(id, false, RecordingSender.Problem.Code), Assert.Single((await api.ImportStoresAsync(stores, ct)).Results));
        Assert.Equal(new(id, false, RecordingSender.Problem.Code), Assert.Single((await api.ImportStoreVendorBranchesAsync(branches, ct)).Results));
        Assert.Empty((await api.ApplyCustomersImportAsync(new([]), ct)).Value.Results);
    }

    private sealed class RecordingSender : ISender
    {
        internal static readonly Error Problem = Error.Problem("Customers.BatchFailed", "Import failed.");

        public object? Request { get; private set; }

        public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
        {
            Request = request;
            object response = request switch
            {
                GetCustomersByIdsQuery lookup => Result.Success<IReadOnlyList<CustomerNameResponse>>([new(lookup.Ids.Single(), "Member customer")]),
                ImportCustomersCommand => Result.Failure<ImportCustomersResult>(Problem),
                ImportStoresCommand => Result.Failure<ImportStoresResult>(Problem),
                ImportStoreVendorBranchesCommand => Result.Failure<ImportStoreVendorBranchesResult>(Problem),
                _ => throw new NotSupportedException()
            };
            return Task.FromResult((TResponse)response);
        }

        public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default) where TRequest : IRequest =>
            throw new NotSupportedException();

        public Task<object?> Send(object request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
