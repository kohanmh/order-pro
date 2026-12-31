using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using Visitor = OrderPro.Modules.FieldSales.Domain.Visitors.VisitorProfile;

namespace OrderPro.Modules.FieldSales.Application.Visitors.Commands.RecordLocation;

internal sealed class RecordVisitorLocationCommandHandler(
    IVisitorProfileCommandRepository visitors,
    IVisitorLocationCommandRepository locations,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<RecordVisitorLocationCommand>
{
    public async Task<Result> Handle(
        RecordVisitorLocationCommand request,
        CancellationToken cancellationToken)
    {
        Result<Visitor> visitor = await VisitorLookup.GetActiveAsync(
            visitors,
            request.SubjectId,
            cancellationToken);
        if (visitor.IsFailure)
        {
            return Result.Failure(visitor.Error);
        }

        Result<VisitorLocation> location = VisitorLocation.Create(
            visitor.Value.Id,
            request.Latitude,
            request.Longitude,
            request.AccuracyMeters,
            request.AltitudeMeters,
            request.SpeedMetersPerSecond,
            request.HeadingDegrees,
            request.CapturedAtUtc.ToUniversalTime(),
            clock.UtcNow);
        if (location.IsFailure)
        {
            return Result.Failure(location.Error);
        }

        locations.Add(location.Value);
        return await unitOfWork.SaveAsync(
            FieldSalesErrors.ConcurrencyConflict,
            FieldSalesErrors.ConcurrencyConflict,
            cancellationToken);
    }
}
