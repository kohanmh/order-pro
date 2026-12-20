using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMutationReceipts;
using System.Security.Cryptography;
using System.Text;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.Idempotency;

internal static class IdempotencyFingerprint
{
    public static string Compute(params object?[] values) =>
        Convert.ToHexStringLower(SHA256.HashData(
            Encoding.UTF8.GetBytes(string.Join('|', values.Select(x => x?.ToString()?.Trim() ?? string.Empty)))));
}
