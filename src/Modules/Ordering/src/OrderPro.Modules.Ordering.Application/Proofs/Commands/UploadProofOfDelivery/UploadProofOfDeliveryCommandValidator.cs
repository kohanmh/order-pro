using OrderPro.Modules.Ordering.Domain.ProofOfDeliveryDeletionJobs;
using FluentValidation;

namespace OrderPro.Modules.Ordering.Application.Proofs.Commands.UploadProofOfDelivery;

internal sealed class UploadProofOfDeliveryCommandValidator : AbstractValidator<UploadProofOfDeliveryCommand>
{
    public UploadProofOfDeliveryCommandValidator()
    {
        RuleFor(x => x.Content).NotNull();
        RuleFor(x => x.Length).GreaterThan(0).LessThanOrEqualTo(10 * 1024 * 1024)
            .WithErrorCode(ProofErrors.SizeInvalid.Code)
            .WithMessage(ProofErrors.SizeInvalid.Description);
        RuleFor(x => x.ContentType).NotEmpty()
            .WithErrorCode(ProofErrors.ContentTypeInvalid.Code)
            .WithMessage(ProofErrors.ContentTypeInvalid.Description);
    }
}
