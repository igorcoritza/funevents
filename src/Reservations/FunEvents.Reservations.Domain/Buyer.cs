namespace FunEvents.Reservations.Domain;

/// <summary>Comprador conocido por el servicio de reservas (se identifica por su código de negocio, p. ej. U001).</summary>
public class Buyer
{
    private Buyer() { }

    public int Id { get; private set; }
    public string Code { get; private set; } = "";
    public string Name { get; private set; } = "";

    public static Buyer Create(string code, string name) =>
        new() { Code = code.Trim().ToUpperInvariant(), Name = name.Trim() };
}
