using FunEvents.Contracts;
using FunEvents.Inventory.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace FunEvents.Inventory.Api.Endpoints;

public static class AvailabilityEndpoints
{
    public static void MapAvailabilityEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/v1/events/{code}/availability", async (string code, InventoryDbContext db, CancellationToken ct) =>
        {
            var normalized = code.Trim().ToUpperInvariant();
            var stock = await db.Stocks.AsNoTracking().SingleOrDefaultAsync(s => s.EventCode == normalized, ct);

            return stock is null
                ? Results.Problem(title: "Evento no encontrado", detail: $"No hay inventario para '{code}'.", statusCode: StatusCodes.Status404NotFound)
                : Results.Ok(new AvailabilityResponse(stock.EventCode, stock.Available));
        });
    }
}
