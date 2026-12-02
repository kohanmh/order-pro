using OrderPro.Modules.Pricing.Domain;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Abstractions.Customers;

namespace OrderPro.Modules.Pricing.Infrastructure.Http;

internal sealed class CustomersHttpClient(HttpClient httpClient) : ICustomersClient
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<Result> EnsurePricingScopeAsync(
        Guid? customerId,
        Guid? storeId,
        string accessToken,
        CancellationToken cancellationToken = default)
    {
        if (customerId is null)
        {
            return storeId is null
                ? Result.Success()
                : Result.Failure(PricingErrors.InvalidPricingScope);
        }

        if (string.IsNullOrWhiteSpace(accessToken))
        {
            return Result.Failure(PricingErrors.AccessTokenRequired);
        }

        if (storeId is null)
        {
            Result<CustomerDto?> customer = await GetAsync<CustomerDto>(
                $"v1/customers/{customerId.Value:D}",
                accessToken,
                cancellationToken);

            if (customer.IsFailure)
            {
                return Result.Failure(customer.Error);
            }

            return customer.Value is null
                ? Result.Failure(PricingErrors.InvalidPricingScope)
                : Result.Success();
        }

        Result<IReadOnlyList<StoreItemDto>?> stores = await GetAsync<IReadOnlyList<StoreItemDto>>(
            $"v1/me/customers/{customerId.Value:D}/stores",
            accessToken,
            cancellationToken);

        if (stores.IsFailure)
        {
            return Result.Failure(stores.Error);
        }

        bool owns = stores.Value is not null
            && stores.Value.Any(x => x.Id == storeId.Value);

        return owns
            ? Result.Success()
            : Result.Failure(PricingErrors.InvalidPricingScope);
    }

    public async Task<Result<IReadOnlyList<Guid>>> GetOrderableVendorBranchIdsAsync(
        Guid customerId,
        Guid storeId,
        string accessToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(accessToken))
        {
            return Result.Failure<IReadOnlyList<Guid>>(PricingErrors.AccessTokenRequired);
        }

        Result<OrderableBranchesDto?> branches = await GetAsync<OrderableBranchesDto>(
            $"v1/customers/{customerId:D}/stores/{storeId:D}/orderable-branches",
            accessToken,
            cancellationToken);

        if (branches.IsFailure)
        {
            return Result.Failure<IReadOnlyList<Guid>>(branches.Error);
        }

        if (branches.Value is null)
        {
            return Result.Failure<IReadOnlyList<Guid>>(PricingErrors.CustomerStoreAccessDenied);
        }

        return Result.Success<IReadOnlyList<Guid>>(branches.Value.VendorBranchIds);
    }

    public async Task<Result<IReadOnlyList<OrderableBranch>>> GetOrderableBranchesAsync(
        Guid customerId,
        Guid storeId,
        string accessToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(accessToken))
        {
            return Result.Failure<IReadOnlyList<OrderableBranch>>(PricingErrors.AccessTokenRequired);
        }

        Result<OrderableBranchesDto?> branches = await GetAsync<OrderableBranchesDto>(
            $"v1/customers/{customerId:D}/stores/{storeId:D}/orderable-branches",
            accessToken,
            cancellationToken);

        if (branches.IsFailure)
        {
            return Result.Failure<IReadOnlyList<OrderableBranch>>(branches.Error);
        }

        if (branches.Value is null)
        {
            return Result.Failure<IReadOnlyList<OrderableBranch>>(PricingErrors.CustomerStoreAccessDenied);
        }

        if (branches.Value.Branches is { Count: > 0 } items)
        {
            return Result.Success<IReadOnlyList<OrderableBranch>>(
            [
                .. items
                    .Where(item => item.VendorBranchId != Guid.Empty)
                    .Select(item => new OrderableBranch(item.VendorBranchId, item.VendorId))
            ]);
        }

        // Older Customers deployments expose branch ids only; vendor stays empty
        // and callers fall back to branch-id scoping for those rows.
        return Result.Success<IReadOnlyList<OrderableBranch>>(
        [
            .. branches.Value.VendorBranchIds
                .Where(id => id != Guid.Empty)
                .Select(id => new OrderableBranch(id, Guid.Empty))
        ]);
    }

    private async Task<Result<T?>> GetAsync<T>(
        string relativeUrl,
        string accessToken,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, relativeUrl);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        HttpResponseMessage response;
        try
        {
            response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (HttpRequestException)
        {
            return Result.Failure<T?>(PricingErrors.CustomerStoreAccessDenied);
        }

        using (response)
        {
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                return Result.Failure<T?>(PricingErrors.CustomerStoreAccessDenied);
            }

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return Result.Failure<T?>(PricingErrors.InvalidPricingScope);
            }

            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<T?>(PricingErrors.CustomerStoreAccessDenied);
            }

            T? payload = await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken);
            return Result.Success(payload);
        }
    }

    private sealed record CustomerDto(Guid Id);

    private sealed record StoreItemDto(Guid Id);

    private sealed record OrderableBranchDto(Guid VendorBranchId, Guid VendorId);

    private sealed record OrderableBranchesDto(
        Guid CustomerId,
        Guid StoreId,
        IReadOnlyList<Guid> VendorBranchIds,
        IReadOnlyList<OrderableBranchDto>? Branches = null);
}
