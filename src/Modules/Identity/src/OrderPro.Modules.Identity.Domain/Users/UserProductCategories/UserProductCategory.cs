using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
namespace OrderPro.Modules.Identity.Domain.Users.UserProductCategories;

public sealed class UserProductCategory
{
    private UserProductCategory()
    {
    }

    public Guid UserId { get; private set; }
    public Guid CategoryId { get; private set; }

    public static UserProductCategory Create(Guid userId, Guid categoryId) =>
        new()
        {
            UserId = userId,
            CategoryId = categoryId
        };
}
