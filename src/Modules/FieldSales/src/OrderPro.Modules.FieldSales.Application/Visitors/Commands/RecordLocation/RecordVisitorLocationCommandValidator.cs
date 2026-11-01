using FluentValidation;

namespace OrderPro.Modules.FieldSales.Application.Visitors.Commands.RecordLocation;

internal sealed class RecordVisitorLocationCommandValidator : AbstractValidator<RecordVisitorLocationCommand>
{
    public RecordVisitorLocationCommandValidator()
    {
        RuleFor(x => x.SubjectId).NotEmpty();
        RuleFor(x => x.Latitude).InclusiveBetween(-90, 90);
        RuleFor(x => x.Longitude).InclusiveBetween(-180, 180);
        RuleFor(x => x.AccuracyMeters).InclusiveBetween(0, 100_000).When(x => x.AccuracyMeters.HasValue);
        RuleFor(x => x.SpeedMetersPerSecond).InclusiveBetween(0, 200).When(x => x.SpeedMetersPerSecond.HasValue);
        RuleFor(x => x.HeadingDegrees).InclusiveBetween(0, 359.999m).When(x => x.HeadingDegrees.HasValue);
        RuleFor(x => x.CapturedAtUtc).NotEmpty();
    }
}
