namespace FunEvents.Inventory.Domain;

/// <summary>
/// Resultado de procesar una petición de reserva. La clave es el ReservationId, así que procesar
/// dos veces la misma reserva nunca descuenta dos veces (idempotencia a nivel de negocio).
/// </summary>
public class StockHold
{
    private StockHold() { }

    public Guid ReservationId { get; private set; }
    public string EventCode { get; private set; } = "";
    public int Quantity { get; private set; }
    public bool Granted { get; private set; }

    public static StockHold Create(Guid reservationId, string eventCode, int quantity, bool granted) =>
        new() { ReservationId = reservationId, EventCode = eventCode, Quantity = quantity, Granted = granted };
}
