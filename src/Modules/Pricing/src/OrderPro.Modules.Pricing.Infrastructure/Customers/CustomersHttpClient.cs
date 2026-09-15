using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Abstractions.Customers;
using OrderPro.Modules.Pricing.Domain;

namespace OrderPro.Modules.Pricing.Infrastructure.Customers;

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
            $"v1/customers/{customerId.Value:D}/stores",
            accessToken,
            cancellationToken);

        if (stores.IsFailure)
        {
            return Result.Failure(stores.Error);
        }

        bool owns = stores.Value is not null
            && stores.Value.Any(x => x.Id == storeId.Value && x.CustomerId == customerId.Value && x.IsActive);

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

    private sealed record StoreItemDto(Guid Id, Guid CustomerId, bool IsActive);

    private sealed record OrderableBranchesDto(Guid CustomerId, Guid StoreId, IReadOnlyList<Guid> VendorBranchIds);
}
