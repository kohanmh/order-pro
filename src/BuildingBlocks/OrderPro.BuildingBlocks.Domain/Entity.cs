using System.Runtime.CompilerServices;

namespace OrderPro.BuildingBlocks.Domain;

public abstract class Entity<TId> where TId : notnull
{
    protected Entity()
    {
    }
    protected Entity(TId id)
    {
        if (EqualityComparer<TId>.Default.Equals(id, default!))
        {
            throw new ArgumentException("Entity identifier cannot be empty.", nameof(id));
        }
        Id = id;
    }

    public TId Id { get; private set; } = default!;

    public override bool Equals(object? obj) =>
        obj is Entity<TId> other && EntityEquals(other);

    private bool EntityEquals(Entity<TId> other)
    {
        if (other.GetType() != GetType())
        {
            return false;
        }

        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return !IsTransient()
            && !other.IsTransient()
            && EqualityComparer<TId>.Default.Equals(Id, other.Id);
    }

    public override int GetHashCode() =>
        IsTransient()
            ? RuntimeHelpers.GetHashCode(this)
            : HashCode.Combine(GetType(), Id);

    private bool IsTransient() =>
        EqualityComparer<TId>.Default.Equals(Id, default!);
}
public abstract class Entity : Entity<Guid>
{
    protected Entity()
    {
    }

    protected Entity(Guid id) : base(id)
    {
    }
}
