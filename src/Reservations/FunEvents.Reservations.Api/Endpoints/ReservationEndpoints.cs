using FunEvents.Contracts;
using FunEvents.Messaging;
using FunEvents.Reservations.Api.Clients;
using FunEvents.Reservations.Api.Infrastructure;
using FunEvents.Reservations.Domain;
using Microsoft.EntityFrameworkCore;

namespace FunEvents.Reservations.Api.Endpoints;

public static class ReservationEndpoints
{
    public static void MapReservationEndpoints(this IEndpointRouteBuilder app)
    {
        // Crea la reserva en estado Pending y responde 202: la confirmación es asíncrona (Inventory).
        app.MapPost("/v1/events/{code}/reservations", async (
            string code, CreateReservationRequest request, ReservationsDbContext db, CatalogClient catalog, ILogger<Program> log, CancellationToken ct) =>
        {
            if (request.Quantity is < 1 or > Reservation.MaxQuantity)
                return Problem(400, "Cantidad no válida", $"La cantidad debe estar entre 1 y {Reservation.MaxQuantity}.");

            var buyerCode = (request.UserCode ?? "").Trim().ToUpperInvariant();
            if (!await db.Buyers.AnyAsync(b => b.Code == buyerCode, ct))
                return Problem(404, "Usuario no encontrado", $"No existe el usuario '{request.UserCode}'.");

            bool eventExists;
            try { eventExists = await catalog.EventExistsAsync(code, ct); }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                // Catalog caído, timeout o circuit breaker abierto (Polly): es un fallo de una dependencia, no un 500.
                log.LogWarning(ex, "No se pudo consultar Catalog para el evento {Code}", code);
                return Problem(503, "Catálogo no disponible", "No se pudo comprobar el evento. Inténtalo de nuevo más tarde.");
            }
            if (!eventExists)
                return Problem(404, "Evento no encontrado", $"No existe el evento '{code}'.");

            var reservation = Reservation.Create(code, buyerCode, request.Quantity);
            db.Reservations.Add(reservation);
            // Misma transacción: la reserva y el mensaje para Inventory se guardan juntos (outbox).
            db.AddToOutbox("inventory", new ReservationRequested(reservation.Id, reservation.EventCode, reservation.Quantity));
            await db.SaveChangesAsync(ct);

            return Results.Accepted($"/v1/reservations/{reservation.Id}", ToResponse(reservation));
        });

        app.MapGet("/v1/reservations/{id:guid}", async (Guid id, ReservationsDbContext db, CancellationToken ct) =>
        {
            var reservation = await db.Reservations.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id, ct);
            return reservation is null
                ? Problem(404, "Reserva no encontrada", $"No existe la reserva '{id}'.")
                : Results.Ok(ToResponse(reservation));
        });
    }

    private static ReservationResponse ToResponse(Reservation r) =>
        new(r.Id, r.EventCode, r.BuyerCode, r.Quantity, r.Status.ToString(), r.RejectionReason);

    private static IResult Problem(int status, string title, string detail) =>
        Results.Problem(title: title, detail: detail, statusCode: status);
}
