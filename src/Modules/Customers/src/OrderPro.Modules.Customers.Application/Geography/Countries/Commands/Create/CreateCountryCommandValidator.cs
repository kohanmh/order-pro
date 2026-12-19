using FluentValidation;

namespace OrderPro.Modules.Customers.Application.Geography.Countries.Commands.Create;

internal sealed class CreateCountryCommandValidator : AbstractValidator<CreateCountryCommand>
{
    public CreateCountryCommandValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Country name is required.")
            .MaximumLength(200).WithMessage("Country name must be at most 200 characters.");

        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("Country code is required.")
            .MaximumLength(10).WithMessage("Country code must be at most 10 characters.");
    }
}