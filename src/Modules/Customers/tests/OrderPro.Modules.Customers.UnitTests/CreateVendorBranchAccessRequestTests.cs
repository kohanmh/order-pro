using System.Reflection;
using System.Linq.Expressions;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;
using OrderPro.Modules.Customers.Application.Customers.Queries.Access;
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
        IPricingQueryApi pricing = Stub<IPricingQueryApi>.Create((method, arguments) =>
        {
            Assert.Equal(nameof(IPricingQueryApi.GetVendorsAsync), method);
            Assert.Equal(token, Assert.IsType<CancellationToken>(Assert.Single(arguments)));
            return Task.FromResult<IReadOnlyList<VendorLookup>>(
                vendorExists ? [new VendorLookup(_command.VendorId, "001", "Vendor", true)] : []);
        });
        ICustomerCommandRepository customers = Stub<ICustomerCommandRepository>.Create((method, arguments) =>
        {
            Assert.Equal(nameof(ICustomerCommandRepository.ExistsAsync), method);
            Assert.IsAssignableFrom<Expression<Func<Customer, bool>>>(arguments[0]);
            Assert.Equal(token, arguments[1]);
            return Task.FromResult(customerExists);
        });
        IStoreCommandRepository stores = Stub<IStoreCommandRepository>.Create((method, arguments) =>
        {
            if (method == nameof(IStoreCommandRepository.ExistsAsync))
            {
                Assert.IsAssignableFrom<Expression<Func<Store, bool>>>(arguments[0]);
                Assert.Equal(token, arguments[1]);
                return Task.FromResult(storeExists);
            }

            Assert.Equal(nameof(IStoreCommandRepository.ExistsStoreVendorBranchAsync), method);
            Assert.Equal(new object[] { _command.StoreId, _command.VendorId, token }, arguments);
            return Task.FromResult(vendorMapped);
        });
        ICustomerAccessCommandRepository access = Stub<ICustomerAccessCommandRepository>.Create((method, arguments) =>
        {
            Assert.Equal(new object[] { _command.UserId, _command.CustomerId, token }, arguments);
            return method switch
            {
                nameof(ICustomerAccessCommandRepository.IsMemberAsync) => Task.FromResult(true),
                nameof(ICustomerAccessCommandRepository.GetStoreGrantIdsAsync) => Task.FromResult<IReadOnlyList<Guid>>([]),
                _ => throw new InvalidOperationException(method)
            };
        });
        ICustomersUnitOfWork unitOfWork = Stub<ICustomersUnitOfWork>.Create((_, _) => Task.CompletedTask);
        ITransactionExecutor<ICustomersUnitOfWork> transactions = Stub<ITransactionExecutor<ICustomersUnitOfWork>>.Create((method, arguments) =>
        {
            Assert.Equal(nameof(ITransactionExecutor<ICustomersUnitOfWork>.ExecuteAsync), method);
            Assert.Same(unitOfWork, arguments[0]);
            Assert.Equal(TransactionIsolation.Serializable, arguments[2]);
            Assert.True(Assert.IsType<bool>(arguments[3]));
            Assert.Equal(token, Assert.IsType<CancellationToken>(arguments[4]));
            return Assert.IsType<Func<CancellationToken, Task<Result>>>(arguments[1])(token);
        });
        return new CreateVendorBranchAccessRequestCommandHandler(
            repository, stores, pricing, customers, access, new MemberScope(), unitOfWork, transactions, new FixedClock());
    }

    private sealed class MemberScope : ICustomerSearchScope
    {
        public Task<Result<CustomerSearchScope>> ResolveAsync(Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success(new CustomerSearchScope(userId, CanReadDirectory: false)));
    }

    private sealed class FixedClock : IDateTimeProvider
    {
        public DateTime UtcNow => RequestedAt;
        public DateTime Now => UtcNow;
    }

    private sealed class RequestRepository(Error? error = null) : IVendorBranchAccessRequestCommandRepository
    {
        public List<VendorBranchAccessRequest> Requests { get; } = [];

        public Task<Result> StageIfEligibleAsync(
            VendorBranchAccessRequest request, CancellationToken cancellationToken)
        {
            Assert.Equal(TestContext.Current.CancellationToken, cancellationToken);
            Requests.Add(request);
            return Task.FromResult(error is null ? Result.Success() : Result.Failure(error));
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
