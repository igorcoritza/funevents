namespace FunEvents.Api.Domain;

public class Event
{
    public int Id { get; set; }
    public required string Code { get; set; }
    public required string Name { get; set; }
    public DateTime StartsAt { get; set; }
    public int Capacity { get; set; }
    /// <summary>Entradas libres. Se descuenta de forma atómica al reservar.</summary>
    public int Available { get; set; }
}
