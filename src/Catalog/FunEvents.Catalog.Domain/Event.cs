namespace FunEvents.Catalog.Domain;

/// <summary>
/// Catalog event. This service only knows the descriptive data and the total capacity;
/// the available tickets belong to the Inventory service.
/// </summary>
public class Event
{
    public int Id { get; private set; }
    public string Code { get; private set; }
    public string Name { get; private set; }
    public DateTime StartsAt { get; private set; }
    public int Capacity { get; private set; }

    private Event() { Code = Name = string.Empty; } // for EF Core

    public static Event Create(string code, string name, DateTime startsAtUtc, int capacity)
    {
        if (string.IsNullOrWhiteSpace(code)) throw new DomainException("El código del evento es obligatorio.");
        if (string.IsNullOrWhiteSpace(name)) throw new DomainException("El nombre del evento es obligatorio.");
        if (capacity <= 0) throw new DomainException("El aforo debe ser mayor que cero.");

        return new Event { Code = code.Trim().ToUpperInvariant(), Name = name.Trim(), StartsAt = startsAtUtc, Capacity = capacity };
    }
}
