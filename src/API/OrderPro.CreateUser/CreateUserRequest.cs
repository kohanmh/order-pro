using System.Text.Json.Serialization;

namespace OrderPro.CreateUser;

internal sealed class CreateUserRequest
{
    [JsonPropertyName("Id")]
    public Guid Id { get; set; }

    [JsonPropertyName("FirstName")]
    public string FirstName { get; set; } = string.Empty;

    [JsonPropertyName("LastName")]
    public string LastName { get; set; } = string.Empty;

    [JsonPropertyName("Mobile")]
    public string Mobile { get; set; } = string.Empty;

    [JsonPropertyName("Email")]
    public string Email { get; set; } = string.Empty;

    [JsonPropertyName("Password")]
    public string Password => $"{Mobile}@Aa";

    [JsonPropertyName("ConfirmPassword")]
    public string ConfirmPassword => Password;
}
