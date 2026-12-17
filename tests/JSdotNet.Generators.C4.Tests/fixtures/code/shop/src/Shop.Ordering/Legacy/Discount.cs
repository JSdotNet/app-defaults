using Shop.Kernel;

namespace Shop.Ordering.Legacy;

// A plain record: no marker and no base, drawn as a value object because the aggregate holds it.
public sealed record Discount(string Reason, Weight? UpTo);

// The same for a record struct, held by an entity and by another value object.
public readonly record struct Weight(decimal Kilograms);

// A record that carries a marker keeps the marker's role.
public sealed record Parcel(string Barcode) : IEntity;

// A plain record no aggregate holds: never drawn and never reported.
public sealed record DiscountRow(string Reason, int Uses);
