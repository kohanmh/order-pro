using System.Globalization;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Stores.Commands.PostalInquiry;
using OrderPro.Modules.Customers.Application.Stores.Commands.Registration;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Identity.PublicApi;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.InquireMyStorePostalCode;

internal sealed class InquireMyStorePostalCodeCommandHandler(
    ICustomerAccessCommandRepository access,
    IIdentityApi identityApi,
    IStorePostalGeographyReader geographyReader,
    IMyStorePostalInquiryStore inquiryStore,
    IMyStorePostalInquirySettings inquirySettings,
    IDateTimeProvider clock) : ICommandHandler<InquireMyStorePostalCodeCommand, InquireMyStorePostalCodeResponse>
{
    public async Task<Result<InquireMyStorePostalCodeResponse>> Handle(
        InquireMyStorePostalCodeCommand request,
        CancellationToken cancellationToken)
    {
        string postalCode = StoreRegistrationInput.NormalizeDigits(request.PostalCode);
        if (postalCode.Length != 10)
        {
            return Result.Failure<InquireMyStorePostalCodeResponse>(
                Error.Problem("Stores.InvalidPostalCode", "کد پستی باید ۱۰ رقم باشد."));
        }

        if (request.CustomerId == Guid.Empty
            || !await access.IsMemberAsync(request.UserId, request.CustomerId, cancellationToken))
        {
            return Result.Failure<InquireMyStorePostalCodeResponse>(StoreErrors.CustomerNotFound);
        }

        Result<IdentityPostalCodeInquiryResult> inquiry =
            await identityApi.InquirePostalCodeAsync(postalCode, cancellationToken);
        if (inquiry.IsFailure)
        {
            return Result.Failure<InquireMyStorePostalCodeResponse>(inquiry.Error);
        }

        IdentityPostalCodeInquiryResult row = inquiry.Value;
        if (!string.Equals(StoreRegistrationInput.NormalizeDigits(row.PostalCode), postalCode, StringComparison.Ordinal))
        {
            return Result.Failure<InquireMyStorePostalCodeResponse>(
                Error.Problem("Stores.InvalidPostalCode", "کد پستی باید ۱۰ رقم باشد."));
        }

        string address = (row.Address ?? string.Empty).Trim();
        if (address.Length == 0)
        {
            return Result.Failure<InquireMyStorePostalCodeResponse>(
                Error.Problem("Stores.InvalidPostalAddress", "آدرس استعلام کد پستی نامعتبر است."));
        }

        if (!TryParseCoordinate(row.Latitude, -90, 90, out decimal latitude)
            || !TryParseCoordinate(row.Longitude, -180, 180, out decimal longitude))
        {
            return Result.Failure<InquireMyStorePostalCodeResponse>(
                Error.Problem("Stores.InvalidCoordinates", "موقعیت فروشگاه روی نقشه معتبر نیست."));
        }

        latitude = decimal.Round(latitude, 10, MidpointRounding.AwayFromZero);
        longitude = decimal.Round(longitude, 10, MidpointRounding.AwayFromZero);

        string? provinceName = NullIfWhiteSpace(row.Province);
        string? localityName = NullIfWhiteSpace(row.LocalityName);
        int? cityId = await geographyReader.ResolveCityIdAsync(
            row.LocalityType,
            provinceName,
            localityName,
            cancellationToken);
        // Only expose a city name when an internal CityId was matched.
        string? cityName = cityId is null ? null : localityName;

        DateTime now = clock.UtcNow;
        TimeSpan ttl = inquirySettings.InquiryTtl;
        var verificationId = Guid.NewGuid();
        var record = new MyStorePostalInquiryRecord(
            verificationId,
            request.CustomerId,
            request.UserId,
            postalCode,
            address,
            latitude,
            longitude,
            cityId,
            provinceName,
            cityName,
            now.Add(ttl));

        await inquiryStore.SaveAsync(record, ttl, cancellationToken);

        return new InquireMyStorePostalCodeResponse(
            verificationId,
            postalCode,
            address,
            latitude,
            longitude,
            cityId,
            provinceName,
            cityName);
    }

    private static bool TryParseCoordinate(string? value, decimal min, decimal max, out decimal coordinate)
    {
        coordinate = default;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        if (!decimal.TryParse(value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out decimal parsed))
        {
            return false;
        }

        if (parsed < min || parsed > max)
        {
            return false;
        }

        coordinate = parsed;
        return true;
    }

    private static string? NullIfWhiteSpace(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}