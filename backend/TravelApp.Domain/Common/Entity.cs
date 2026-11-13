namespace TravelApp.Domain.Common;

public abstract class Entity
{
    // Time-ordered UUIDv7 keys keep B-tree index inserts sequential.
    public Guid Id { get; protected init; } = Guid.CreateVersion7();
}
