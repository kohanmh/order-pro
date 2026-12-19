using FluentValidation;

namespace OrderPro.Modules.Customers.Application.Geography.Cities.Commands.Create;

internal sealed class CreateCityCommandValidator : AbstractValidator<CreateCityCommand>
{
    public CreateCityCommandValidator()
    {
        RuleFor(x => x.ProvinceId)
            .GreaterThan(0).WithMessage("ProvinceId must be greater than 0.");

        RuleFor(c => c.Name)
            .NotEmpty()
            .MaximumLength(200).WithMessage("The city name must be at most 200 characters.");
    }
}