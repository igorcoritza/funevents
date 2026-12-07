namespace FunEvents.Catalog.Domain;

/// <summary>
/// Evento del catálogo. Este servicio solo conoce los datos descriptivos y el aforo total;
/// las entradas disponibles pertenecen al servicio Inventory.
/// </summary>
public class Event
{
    public int Id { get; private set; }
    public string Code { get; private set; }
    public string Name { get; private set; }
    public DateTime StartsAt { get; private set; }
    public int Capacity { get; private set; }

    private Event() { Code = Name = string.Empty; } // para EF Core

    public static Event Create(string code, string name, DateTime startsAtUtc, int capacity)
    {
        if (string.IsNullOrWhiteSpace(code)) throw new DomainException("El código del evento es obligatorio.");
        if (string.IsNullOrWhiteSpace(name)) throw new DomainException("El nombre del evento es obligatorio.");
        if (capacity <= 0) throw new DomainException("El aforo debe ser mayor que cero.");

        return new Event { Code = code.Trim().ToUpperInvariant(), Name = name.Trim(), StartsAt = startsAtUtc, Capacity = capacity };
    }
}
