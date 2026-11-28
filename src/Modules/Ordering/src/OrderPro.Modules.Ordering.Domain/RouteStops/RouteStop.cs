
using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.Modules.Ordering.Domain.ProofOfDeliveryDeletionJobs;

namespace OrderPro.Modules.Ordering.Domain.RouteStops;

public sealed class RouteStop : AggregateRoot
{
    private RouteStop()
    {
    }

    private RouteStop(
        Guid id,
        Guid routeId,
        Guid orderId,
        int sequence,
        string deliveryAddressSnapshot,
        string recipientName,
        string recipientPhone)
        : base(id)
    {
        RouteId = routeId;
        OrderId = orderId;
        Sequence = sequence;
        DeliveryAddressSnapshot = deliveryAddressSnapshot;
        RecipientName = recipientName;
        RecipientPhone = recipientPhone;
        FailureReason = string.Empty;
    }

    public Guid RouteId { get; private set; }
    public Guid OrderId { get; private set; }
    public int Sequence { get; private set; }
    public RouteStopStatus Status { get; private set; }
    public string DeliveryAddressSnapshot { get; private set; } = null!;
    public string RecipientName { get; private set; } = null!;
    public string RecipientPhone { get; private set; } = null!;
    public string? ProofSignatureObjectKey { get; private set; }
    public string? ProofPhotoObjectKey { get; private set; }
    public decimal? Latitude { get; private set; }
    public decimal? Longitude { get; private set; }
    public string FailureReason { get; private set; } = null!;
    public DateTime? DeliveredAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public DeliveryRoute Route { get; private set; } = null!;

    public static Result<RouteStop> Create(
        Guid routeId,
        Guid orderId,
        int sequence,
        string address,
        string recipient,
        string phone)
    {
        if (routeId == Guid.Empty || orderId == Guid.Empty || sequence <= 0)
        {
            return Result.Failure<RouteStop>(RoutingErrors.InvalidStopIdentity);
        }

        if (string.IsNullOrWhiteSpace(address))
        {
            return Result.Failure<RouteStop>(RoutingErrors.AddressRequired);
        }

        Result<string> recipientName = OrderingText.Optional(recipient, 200, RoutingErrors.TextTooLong);
        if (recipientName.IsFailure)
        {
            return Result.Failure<RouteStop>(recipientName.Error);
        }

        Result<string> recipientPhone = OrderingText.Optional(phone, 30, RoutingErrors.TextTooLong);
        if (recipientPhone.IsFailure)
        {
            return Result.Failure<RouteStop>(recipientPhone.Error);
        }

        return new RouteStop(
            Guid.NewGuid(),
            routeId,
            orderId,
            sequence,
            address.Trim(),
            recipientName.Value,
            recipientPhone.Value);
    }

    public Result Deliver(
        string? signatureKey,
        string? photoKey,
        decimal? latitude,
        decimal? longitude,
        DateTime now,
        string? recipientName = null,
        string? recipientPhone = null)
    {
        if (Status == RouteStopStatus.Delivered)
        {
            return Result.Success();
        }

        if (Status != RouteStopStatus.Pending)
        {
            return Result.Failure(RoutingErrors.StopNotPending);
        }

        Result<string> actualRecipient = string.IsNullOrWhiteSpace(recipientName)
            ? RecipientName
            : OrderingText.Optional(recipientName, 200, RoutingErrors.TextTooLong);
        if (actualRecipient.IsFailure)
        {
            return Result.Failure(actualRecipient.Error);
        }

        if (string.IsNullOrWhiteSpace(actualRecipient.Value) || string.IsNullOrWhiteSpace(signatureKey) && string.IsNullOrWhiteSpace(photoKey))
        {
            return Result.Failure(RoutingErrors.RecipientAndProofRequired);
        }

        Result coordinates = ValidateCoordinates(latitude, longitude);
        if (coordinates.IsFailure)
        {
            return coordinates;
        }

        Result<string?> signature = NormalizeProof(signatureKey, ProofKind.Signature);
        if (signature.IsFailure)
        {
            return Result.Failure(signature.Error);
        }

        Result<string?> photo = NormalizeProof(photoKey, ProofKind.Photo);
        if (photo.IsFailure)
        {
            return Result.Failure(photo.Error);
        }

        if (recipientPhone is not null)
        {
            Result<string> phone = OrderingText.Optional(recipientPhone, 30, RoutingErrors.TextTooLong);
            if (phone.IsFailure)
            {
                return Result.Failure(phone.Error);
            }

            RecipientPhone = phone.Value;
        }

        RecipientName = actualRecipient.Value;
        ProofSignatureObjectKey = signature.Value;
        ProofPhotoObjectKey = photo.Value;
        Latitude = latitude;
        Longitude = longitude;
        Status = RouteStopStatus.Delivered;
        DeliveredAtUtc = now;
        return Result.Success();
    }

    public Result<ExpiredProofReference?> ExpireSignatureProof()
    {
        if (string.IsNullOrWhiteSpace(ProofSignatureObjectKey))
        {
            return Result.Success<ExpiredProofReference?>(null);
        }

        Result<string> name = ProofOfDeliveryDeletionJob.ValidateName(ProofSignatureObjectKey, ProofKind.Signature);
        if (name.IsFailure)
        {
            return Result.Failure<ExpiredProofReference?>(name.Error);
        }

        ProofSignatureObjectKey = null;
        return new ExpiredProofReference(name.Value, ProofKind.Signature);
    }

    public Result<ExpiredProofReference?> ExpirePhotoProof()
    {
        if (string.IsNullOrWhiteSpace(ProofPhotoObjectKey))
        {
            return Result.Success<ExpiredProofReference?>(null);
        }

        Result<string> name = ProofOfDeliveryDeletionJob.ValidateName(ProofPhotoObjectKey, ProofKind.Photo);
        if (name.IsFailure)
        {
            return Result.Failure<ExpiredProofReference?>(name.Error);
        }

        ProofPhotoObjectKey = null;
        return new ExpiredProofReference(name.Value, ProofKind.Photo);
    }

    public Result SetSequence(int sequence)
    {
        if (sequence <= 0)
        {
            return Result.Failure(RoutingErrors.InvalidStopIdentity);
        }

        Sequence = sequence;
        return Result.Success();
    }

    public Result Fail(string reason, DateTime now)
    {
        if (Status == RouteStopStatus.Failed)
        {
            return Result.Success();
        }

        if (Status != RouteStopStatus.Pending)
        {
            return Result.Failure(RoutingErrors.StopNotPending);
        }

        string trimmed = (reason ?? string.Empty).Trim();
        if (trimmed.Length is 0 or > 1000)
        {
            return Result.Failure(RoutingErrors.InvalidFailureReason);
        }

        FailureReason = trimmed;
        Status = RouteStopStatus.Failed;
        DeliveredAtUtc = now;
        return Result.Success();
    }

    private static Result ValidateCoordinates(decimal? latitude, decimal? longitude)
    {
        if (latitude is < -90 or > 90 || longitude is < -180 or > 180)
        {
            return Result.Failure(RoutingErrors.InvalidCoordinates);
        }

        return Result.Success();
    }

    private static Result<string?> NormalizeProof(string? value, ProofKind kind)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return Result.Success<string?>(null);
        }

        Result<string> name = ProofOfDeliveryDeletionJob.ValidateName(value, kind);
        return name.IsFailure ? Result.Failure<string?>(name.Error) : name.Value;
    }
}
