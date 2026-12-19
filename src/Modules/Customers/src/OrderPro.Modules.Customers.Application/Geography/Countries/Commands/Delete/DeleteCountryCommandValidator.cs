using FluentValidation;

namespace OrderPro.Modules.Customers.Application.Geography.Countries.Commands.Delete;

internal sealed class DeleteCountryCommandValidator : AbstractValidator<DeleteCountryCommand>
{
    public DeleteCountryCommandValidator()
    {
        RuleFor(x => x.CountryId)
            .GreaterThan(0).WithMessage("Id must be greater than 0.");
    }
}