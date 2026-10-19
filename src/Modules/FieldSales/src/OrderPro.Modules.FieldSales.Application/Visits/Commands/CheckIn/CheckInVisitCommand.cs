using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.FieldSales.Application.Visits.Commands.CheckIn;

public sealed record CheckInVisitCommand(
    Guid SubjectId,
    Guid VisitId,
    decimal? Latitude,
    decimal? Longitude,
    string? NfcTagUid,
    bool? NfcSignatureValid,
    string? QrCode) : ICommand<VisitCheckInResponse>;
