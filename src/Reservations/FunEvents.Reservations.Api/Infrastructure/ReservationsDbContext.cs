using FunEvents.Messaging;
using Microsoft.EntityFrameworkCore;

namespace FunEvents.Reservations.Api.Infrastructure;

public class ReservationsDbContext(DbContextOptions<ReservationsDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder b)
    {
        b.AddMessaging(); // tablas Outbox e Inbox (el relay lee el Outbox; el consumidor usa el Inbox)
    }
}
