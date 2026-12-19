using FluentValidation;

namespace OrderPro.Modules.Customers.Application.Geography.Cities.Commands.Delete;

internal sealed class DeleteCityCommandValidator : AbstractValidator<DeleteCityCommand>
{
    public DeleteCityCommandValidator()
    {
        RuleFor(x => x.CityId)
            .GreaterThan(0).WithMessage("Id must be greater than 0.");
    }
}