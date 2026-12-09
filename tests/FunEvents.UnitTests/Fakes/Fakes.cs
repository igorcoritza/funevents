using FunEvents.Inventory.Domain;
using FunEvents.Messaging;
using FunEvents.Reservations.Domain;

namespace FunEvents.UnitTests.Fakes;

/// <summary>Records what a handler adds to the outbox (destination + message), nothing is sent anywhere.</summary>
public sealed class FakeOutbox : IOutbox
{
    public List<(string Destination, object Message)> Sent { get; } = [];
    public void Add<TMessage>(string destination, TMessage message) where TMessage : notnull => Sent.Add((destination, message));
    public IEnumerable<T> Of<T>() => Sent.Select(s => s.Message).OfType<T>();
}

public sealed class FakeInventoryRepository : IInventoryRepository
{
    public List<EventStock> Stocks { get; } = [];
    public List<StockHold> Holds { get; } = [];

    public Task<EventStock?> GetStockAsync(string eventCode, CancellationToken ct) =>
        Task.FromResult(Stocks.SingleOrDefault(s => s.EventCode == eventCode));
    public Task<StockHold?> GetHoldAsync(Guid reservationId, CancellationToken ct) =>
        Task.FromResult(Holds.SingleOrDefault(h => h.ReservationId == reservationId));
    public Task<bool> HoldExistsAsync(Guid reservationId, CancellationToken ct) =>
        Task.FromResult(Holds.Any(h => h.ReservationId == reservationId));
    public void AddHold(StockHold hold) => Holds.Add(hold);
}

public sealed class FakeParkedMessageRepository : IParkedMessageRepository
{
    public List<ParkedMessage> Messages { get; } = [];
    public Task<bool> ExistsAsync(string messageId, CancellationToken ct) => Task.FromResult(Messages.Any(m => m.MessageId == messageId));
    public void Add(ParkedMessage message) => Messages.Add(message);
}

public sealed class FakeReservationRepository : IReservationRepository
{
    public List<Reservation> Reservations { get; } = [];

    public Task<Reservation?> GetAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Reservations.SingleOrDefault(r => r.Id == id));
    public void Add(Reservation reservation) => Reservations.Add(reservation);
}
