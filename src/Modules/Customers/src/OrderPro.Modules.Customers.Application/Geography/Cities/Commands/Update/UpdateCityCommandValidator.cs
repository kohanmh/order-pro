using FluentValidation;

namespace OrderPro.Modules.Customers.Application.Geography.Cities.Commands.Update;

internal sealed class UpdateCityCommandValidator : AbstractValidator<UpdateCityCommand>
{
    public UpdateCityCommandValidator()
    {
        RuleFor(x => x.CityId)
            .GreaterThan(0).WithMessage("Id must be greater than 0.");

        RuleFor(x => x.ProvinceId)
            .GreaterThan(0).WithMessage("ProvinceId must be greater than 0.");

        RuleFor(c => c.Name)
            .NotEmpty()
            .MaximumLength(200).WithMessage("The city name must be at most 200 characters.");
    }
}