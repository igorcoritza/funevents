namespace FunEvents.Reservations.Domain;

/// <summary>Buyer known to the reservations service (identified by its business code, e.g. U001).</summary>
public class Buyer
{
    private Buyer() { }

    public int Id { get; private set; }
    public string Code { get; private set; } = "";
    public string Name { get; private set; } = "";

    public static Buyer Create(string code, string name) =>
        new() { Code = code.Trim().ToUpperInvariant(), Name = name.Trim() };
}
