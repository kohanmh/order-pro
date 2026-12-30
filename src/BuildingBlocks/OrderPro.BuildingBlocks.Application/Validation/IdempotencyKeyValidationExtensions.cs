using FluentValidation;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.BuildingBlocks.Application.Validation;

public static class IdempotencyKeyValidationExtensions
{
    // Validate the required raw input without rewriting it. A nonblank key within the
    // raw limit necessarily remains within the same canonical limit after trimming.
    // Use the original FluentValidation error code to retain its localized message.
    public static IRuleBuilderOptions<T, string?> ValidIdempotencyKey<T>(
        this IRuleBuilder<T, string?> ruleBuilder) =>
        ruleBuilder.Must(IdempotencyKey.IsPresent)
            .WithErrorCode("NotEmptyValidator")
            .MaximumLength(IdempotencyKey.MaxLength);
}
