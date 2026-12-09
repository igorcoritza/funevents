using FunEvents.Contracts;
using FunEvents.Messaging;
using FunEvents.Reservations.Api.Clients;
using FunEvents.Reservations.Domain;

namespace FunEvents.Reservations.Api.Endpoints;

public static class ReservationEndpoints
{
    public static void MapReservationEndpoints(this IEndpointRouteBuilder app)
    {
        // Creates the reservation as Pending and replies 202: confirmation is asynchronous (Inventory).
        app.MapPost("/v1/events/{code}/reservations", async (
            string code, CreateReservationRequest request, IBuyerRepository buyers, IReservationRepository reservations, IOutbox outbox, IUnitOfWork uow,
            CatalogClient catalog, ILogger<Program> log, CancellationToken ct) =>
        {
            if (request.Quantity is < 1 or > Reservation.MaxQuantity)
                return Problem(400, "Invalid quantity", $"The quantity must be between 1 and {Reservation.MaxQuantity}.");

            var buyerCode = (request.UserCode ?? "").Trim().ToUpperInvariant();
            if (!await buyers.ExistsAsync(buyerCode, ct))
                return Problem(404, "User not found", $"User '{request.UserCode}' does not exist.");

            EventResponse? ev;
            try { ev = await catalog.GetEventAsync(code, ct); }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                // Catalog down, timeout or open circuit breaker (Polly): a dependency failure, not a 500.
                log.LogWarning(ex, "Could not query Catalog for event {Code}", code);
                return Problem(503, "Catalog unavailable", "The event could not be checked. Please try again later.");
            }
            if (ev is null)
                return Problem(404, "Event not found", $"Event '{code}' does not exist.");

            var now = DateTime.UtcNow;
            if (Reservation.HasStarted(ev.StartsAt, now))
                return Problem(409, "Event already started", $"Event '{code}' has already started and cannot be booked.");

            var reservation = Reservation.Create(code, buyerCode, request.Quantity, ev.StartsAt, now);
            reservations.Add(reservation);
            // Same transaction: the reservation and the message for Inventory are saved together (outbox).
            outbox.Add("inventory", new ReservationRequested(reservation.Id, reservation.EventCode, reservation.Quantity));
            await uow.SaveChangesAsync(ct);

            return Results.Accepted($"/v1/reservations/{reservation.Id}", ToResponse(reservation));
        });

        app.MapGet("/v1/reservations/{id:guid}", async (Guid id, IReservationRepository reservations, CancellationToken ct) =>
        {
            var reservation = await reservations.GetAsync(id, ct);
            return reservation is null
                ? Problem(404, "Reservation not found", $"Reservation '{id}' does not exist.")
                : Results.Ok(ToResponse(reservation));
        });
    }

    private static ReservationResponse ToResponse(Reservation r) =>
        new(r.Id, r.EventCode, r.BuyerCode, r.Quantity, r.Status.ToString(), r.RejectionReason);

    private static IResult Problem(int status, string title, string detail) =>
        Results.Problem(title: title, detail: detail, statusCode: status);
}
