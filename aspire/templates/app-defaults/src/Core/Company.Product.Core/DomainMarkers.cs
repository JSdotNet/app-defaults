namespace Company.Product.Core;

// Domain markers (ADR 0014): each domain type implements its role's marker, so readers and the
// generated C4 code level see the role without reading the type's body.

/// <summary>Marks an aggregate root: the one entry point to its aggregate.</summary>
public interface IAggregateRoot;

/// <summary>Marks a child entity, reached only through its aggregate root.</summary>
public interface IEntity;

/// <summary>Marks a value object: several fields with a rule between them.</summary>
public interface IValueObject;

/// <summary>Marks a domain event: something the business cares about, raised by an aggregate.</summary>
public interface IDomainEvent;
