using FunEvents.Catalog.Api.Infrastructure;
using FunEvents.Contracts;
using Microsoft.EntityFrameworkCore;

namespace FunEvents.Catalog.Api.Endpoints;

public static class EventEndpoints
{
    public static void MapEventEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/v1/events/{code}", async (string code, CatalogDbContext db, CancellationToken ct) =>
        {
            var normalized = code.Trim().ToUpperInvariant();

            var ev = await db.Events
                .AsNoTracking()
                .Where(e => e.Code == normalized)
                .Select(e => new EventResponse(e.Code, e.Name, e.StartsAt, e.Capacity))
                .SingleOrDefaultAsync(ct);

            return ev is null
                ? Results.Problem(title: "Evento no encontrado", detail: $"No existe el evento '{code}'.", statusCode: StatusCodes.Status404NotFound)
                : Results.Ok(ev);
        });
    }
}
