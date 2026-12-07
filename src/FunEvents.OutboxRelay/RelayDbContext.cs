using FunEvents.Messaging;
using Microsoft.EntityFrameworkCore;

namespace FunEvents.OutboxRelay;

/// <summary>
/// El relay solo conoce la tabla Outbox de la base de datos del servicio al que sirve.
/// No tiene migraciones: la tabla la crea y la migra el propio servicio.
/// </summary>
public class RelayDbContext(DbContextOptions<RelayDbContext> options) : DbContext(options)
{
    public DbSet<OutboxMessage> Outbox => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder b) => b.AddOutbox();
}
