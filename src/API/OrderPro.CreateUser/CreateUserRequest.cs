namespace OrderPro.CreateUser;


internal sealed class CreateUserRequest
{
    public Guid UserId { get; set; }
    public string FirstName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    public string Mobile { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string Password => $"{Mobile}@Aa";

    public string ConfirmPassword => Password;
}
