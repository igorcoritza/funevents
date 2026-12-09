using FunEvents.Reservations.Domain;
using Microsoft.EntityFrameworkCore;

namespace FunEvents.Reservations.Api.Infrastructure;

/// <summary>Add does not save: the unit of work commits everything at once.</summary>
public class ReservationRepository(ReservationsDbContext db) : IReservationRepository
{
    public Task<Reservation?> GetAsync(Guid id, CancellationToken ct) =>
        db.Reservations.SingleOrDefaultAsync(r => r.Id == id, ct);

    public void Add(Reservation reservation) => db.Reservations.Add(reservation);
}

public class ParkedMessageRepository(ReservationsDbContext db) : IParkedMessageRepository
{
    public Task<bool> ExistsAsync(string messageId, CancellationToken ct) =>
        db.ParkedMessages.AnyAsync(m => m.MessageId == messageId, ct);

    public void Add(ParkedMessage message) => db.ParkedMessages.Add(message);
}

public class BuyerRepository(ReservationsDbContext db) : IBuyerRepository
{
    public Task<bool> ExistsAsync(string code, CancellationToken ct) =>
        db.Buyers.AnyAsync(b => b.Code == code, ct);
}
