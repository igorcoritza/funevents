using System.Collections.Concurrent;
using Azure.Messaging.ServiceBus;
using FunEvents.Messaging;
using Microsoft.EntityFrameworkCore;

namespace FunEvents.OutboxRelay;

/// <summary>
/// Lee los mensajes pendientes del outbox y los publica en Service Bus.
/// Se puede ejecutar en varias instancias a la vez: cada una RECLAMA un lote poniendo
/// LockedUntil; la columna RowVersion hace que, si dos instancias reclaman la misma fila,
/// solo una consiga guardar. Entrega "al menos una vez": un mensaje puede publicarse dos
/// veces (p. ej. si el proceso cae justo tras enviarlo), y el Inbox del consumidor lo absorbe.
/// </summary>
public class OutboxRelayWorker(IServiceScopeFactory scopes, ServiceBusClient bus, ILogger<OutboxRelayWorker> log)
    : BackgroundService
{
    private const int BatchSize = 20;
    private static readonly TimeSpan Lease = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan IdleDelay = TimeSpan.FromSeconds(1);

    private readonly ConcurrentDictionary<string, ServiceBusSender> _senders = new();

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        log.LogInformation("Relay del outbox iniciado");
        while (!ct.IsCancellationRequested)
        {
            try
            {
                if (await RelayBatchAsync(ct) == 0)
                    await Task.Delay(IdleDelay + TimeSpan.FromMilliseconds(Random.Shared.Next(0, 300)), ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
            catch (Exception ex)
            {
                // Por ejemplo: el servicio todavía no ha creado la tabla Outbox, o la base de datos no responde.
                log.LogWarning(ex, "El relay no pudo leer el outbox; reintento en 2 s");
                await Task.Delay(TimeSpan.FromSeconds(2), ct);
            }
        }
    }

    private async Task<int> RelayBatchAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<RelayDbContext>();

        var now = DateTime.UtcNow;
        var batch = await db.Outbox
            .Where(m => m.ProcessedAt == null && (m.LockedUntil == null || m.LockedUntil < now))
            .OrderBy(m => m.CreatedAt)
            .Take(BatchSize)
            .ToListAsync(ct);
        if (batch.Count == 0) return 0;

        // 1) Reclamar el lote.
        foreach (var m in batch) m.LockedUntil = now + Lease;
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            log.LogDebug("Otra instancia reclamó este lote; se omite");
            return 0;
        }

        // 2) Publicar cada mensaje, por orden.
        for (var i = 0; i < batch.Count; i++)
        {
            var m = batch[i];
            try
            {
                var sender = _senders.GetOrAdd(m.Destination, bus.CreateSender);
                await sender.SendMessageAsync(new ServiceBusMessage(m.Payload)
                {
                    MessageId = m.Id.ToString(),
                    Subject = m.Type,
                    ContentType = "application/json",
                }, ct);

                m.ProcessedAt = DateTime.UtcNow;
                m.LockedUntil = null;
                log.LogInformation("Publicado {Type} {Id} en la cola {Queue}", m.Type, m.Id, m.Destination);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                // Service Bus no responde (el cliente corta a los pocos segundos, ver Program.cs): se reintenta con espera creciente
                // y se SUELTA el resto del lote para no encadenar más esperas con el reclamo caducando.
                m.Attempts++;
                m.LockedUntil = DateTime.UtcNow + TimeSpan.FromSeconds(Math.Min(Math.Pow(2, m.Attempts), 60));
                log.LogWarning(ex, "No se pudo publicar {Type} {Id} (intento {Attempts})", m.Type, m.Id, m.Attempts);
                for (var j = i + 1; j < batch.Count; j++) batch[j].LockedUntil = null;
                break;
            }
        }

        // 3) Marcar los publicados. Si esto falla, se republicarán y el Inbox del consumidor los descarta.
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException ex)
        {
            log.LogWarning(ex, "El reclamo caducó antes de marcar el lote; se republicará (el inbox lo absorbe)");
        }
        return batch.Count;
    }
}
