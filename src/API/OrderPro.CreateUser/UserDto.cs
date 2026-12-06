namespace OrderPro.CreateUser;

internal sealed class UserDto
{
    public Guid Id { get; set; }

    public string FirstName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    public string Mobile { get; set; } = string.Empty;

    public Guid? IdentityId { get; set; } 
}
