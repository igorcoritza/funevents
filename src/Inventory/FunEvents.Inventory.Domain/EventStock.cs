namespace FunEvents.Inventory.Domain;

/// <summary>
/// Entradas disponibles de un evento. Es el único sitio donde se descuenta aforo.
/// RowVersion (token de concurrencia) lo configura la infraestructura: si dos procesos intentan
/// descontar a la vez sobre el mismo valor, uno falla al guardar y reintenta con el dato fresco.
/// </summary>
public class EventStock
{
    private EventStock() { }

    public int Id { get; private set; }
    public string EventCode { get; private set; } = "";
    public int Available { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public static EventStock Create(string eventCode, int capacity)
    {
        if (capacity < 0) throw new ArgumentOutOfRangeException(nameof(capacity));
        return new EventStock { EventCode = eventCode.Trim().ToUpperInvariant(), Available = capacity };
    }

    /// <summary>Descuenta entradas si hay suficientes. Invariante: Available nunca es negativo.</summary>
    public bool TryReserve(int quantity)
    {
        if (quantity <= 0 || quantity > Available) return false;
        Available -= quantity;
        return true;
    }
}
