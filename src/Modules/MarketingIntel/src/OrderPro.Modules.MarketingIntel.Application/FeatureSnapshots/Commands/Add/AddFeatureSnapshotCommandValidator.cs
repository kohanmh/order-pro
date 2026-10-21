using FluentValidation;

namespace OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.Commands.Add;

internal sealed class AddFeatureSnapshotCommandValidator : AbstractValidator<AddFeatureSnapshotCommand>
{
    public AddFeatureSnapshotCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.Version).MaximumLength(32);
    }
}
