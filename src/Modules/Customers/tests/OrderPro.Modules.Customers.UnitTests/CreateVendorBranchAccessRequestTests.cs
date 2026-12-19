using System.Reflection;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.VendorBranchAccessRequests.Commands.Create;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.VendorBranchAccessRequests;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Customers.UnitTests;

public sealed class CreateVendorBranchAccessRequestTests
{
    private static readonly DateTime RequestedAt = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);

    private readonly CreateVendorBranchAccessRequestCommand _command = new(
        Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

    [Fact]
    public async Task CreatesPendingRequestAndReturnsItsId()
    {
        var repository = new RequestRepository();
        CreateVendorBranchAccessRequestCommandHandler handler = CreateHandler(repository);

        Result<Guid> result = await handler.Handle(_command, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        VendorBranchAccessRequest request = Assert.Single(repository.Requests);
        Assert.NotEqual(Guid.Empty, request.Id);
        Assert.Equal(request.Id, result.Value);
        Assert.Equal(_command.UserId, request.RequestedByUserId);
        Assert.Equal(_command.CustomerId, request.CustomerId);
        Assert.Equal(_command.StoreId, request.StoreId);
        Assert.Equal(_command.VendorId, request.VendorId);
        Assert.Equal(VendorBranchAccessRequestStatus.Pending, request.Status);
        Assert.Equal(RequestedAt, request.CreatedAtUtc);
        Assert.Equal(RequestedAt, request.RequestedAtUtc);
    }

    [Theory]
    [InlineData(false, true, true, false)]
    [InlineData(true, false, true, false)]
    [InlineData(true, true, false, false)]
    [InlineData(true, true, true, true)]
    public async Task RejectsIneligibleRequestsWithoutSaving(
        bool vendorExists, bool customerExists, bool storeExists, bool vendorMapped)
    {
        var repository = new RequestRepository();
        CreateVendorBranchAccessRequestCommandHandler handler = CreateHandler(
            repository, vendorExists, customerExists, storeExists, vendorMapped);

        Result<Guid> result = await handler.Handle(_command, TestContext.Current.CancellationToken);

        Error expected = (vendorExists, customerExists, storeExists) switch
        {
            (false, _, _) => StoreErrors.VendorNotFound,
            (_, false, _) => StoreErrors.CustomerNotFound,
            (_, _, false) => StoreErrors.NotFound(_command.StoreId),
            _ => StoreErrors.VendorBranchAlreadyExists
        };
        Assert.True(result.IsFailure);
        Assert.Equal(expected, result.Error);
        Assert.Empty(repository.Requests);
    }

    [Fact]
    public async Task RejectsMissingUserIdWithoutSaving()
    {
        var repository = new RequestRepository();
        CreateVendorBranchAccessRequestCommandHandler handler = CreateHandler(repository);

        Result<Guid> result = await handler.Handle(
            _command with { UserId = Guid.Empty }, TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal(VendorBranchAccessRequestErrors.IdentifiersRequired, result.Error);
        Assert.Empty(repository.Requests);
    }

    [Theory]
    [InlineData("VendorBranchAccessRequests.PendingRequestAlreadyExists")]
    [InlineData("VendorBranchAccessRequests.RequestAlreadyReviewed")]
    [InlineData("VendorBranchAccessRequests.VendorAlreadyActive")]
    [InlineData("VendorBranchAccessRequests.ConcurrencyConflict")]
    public async Task ReturnsRepositoryConflict(string errorCode)
    {
        var conflict = Error.Conflict(errorCode, "The repository rejected the request.");
        var repository = new RequestRepository(conflict);
        CreateVendorBranchAccessRequestCommandHandler handler = CreateHandler(repository);

        Result<Guid> result = await handler.Handle(_command, TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal(conflict, result.Error);
        Assert.Single(repository.Requests);
    }

    private CreateVendorBranchAccessRequestCommandHandler CreateHandler(
        RequestRepository repository,
        bool vendorExists = true,
        bool customerExists = true,
        bool storeExists = true,
        bool vendorMapped = false)
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        IPricingApi pricing = Stub<IPricingApi>.Create((method, arguments) =>
        {
            Assert.Equal(nameof(IPricingApi.GetVendorsAsync), method);
            Assert.Equal(token, Assert.IsType<CancellationToken>(Assert.Single(arguments)));
            return Task.FromResult<IReadOnlyList<VendorLookup>>(
                vendorExists ? [new VendorLookup(_command.VendorId, "001", "Vendor", true)] : []);
        });
        ICustomerRepository customers = Stub<ICustomerRepository>.Create((method, arguments) =>
        {
            Assert.Equal(nameof(ICustomerRepository.ExistsAsync), method);
            Assert.Equal(new object[] { _command.CustomerId, token }, arguments);
            return Task.FromResult(customerExists);
        });
        IStoreRepository stores = Stub<IStoreRepository>.Create((method, arguments) =>
        {
            if (method == nameof(IStoreRepository.ExistsAsync))
            {
                Assert.Equal(new object[] { _command.StoreId, token }, arguments);
                return Task.FromResult(storeExists);
            }

            Assert.Equal(nameof(IStoreRepository.ExistsStoreVendorBranchAsync), method);
            Assert.Equal(new object[] { _command.StoreId, _command.VendorId, token }, arguments);
            return Task.FromResult(vendorMapped);
        });
        return new CreateVendorBranchAccessRequestCommandHandler(repository, stores, pricing, customers, new FixedClock());
    }

    private sealed class FixedClock : IDateTimeProvider
    {
        public DateTime UtcNow => RequestedAt;
        public DateTime Now => UtcNow;
    }

    private sealed class RequestRepository(Error? error = null) : IVendorBranchAccessRequestRepository
    {
        public List<VendorBranchAccessRequest> Requests { get; } = [];

        public Task<Result<Guid>> CreateIfEligibleAsync(
            VendorBranchAccessRequest request, CancellationToken cancellationToken)
        {
            Assert.Equal(TestContext.Current.CancellationToken, cancellationToken);
            Requests.Add(request);
            return Task.FromResult(error is null ? Result.Success(request.Id) : Result.Failure<Guid>(error));
        }
    }

    // DispatchProxy generates a subclass at runtime.
#pragma warning disable CA1852
    internal class Stub<T> : DispatchProxy where T : class
#pragma warning restore CA1852
    {
        private Func<string, object?[], object>? _invoke;

        public static T Create(Func<string, object?[], object> invoke)
        {
            T proxy = Create<T, Stub<T>>();
            ((Stub<T>)(object)proxy)._invoke = invoke;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            _invoke!(targetMethod!.Name, args ?? []);
    }
}
