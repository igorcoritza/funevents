using FunEvents.Catalog.Domain;
using FunEvents.Contracts;

namespace FunEvents.Catalog.Api.Endpoints;

public static class EventEndpoints
{
    public static void MapEventEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/v1/events/{code}", async (string code, IEventRepository events, CancellationToken ct) =>
        {
            var normalized = code.Trim().ToUpperInvariant();

            var ev = await events.GetByCodeAsync(normalized, ct);

            return ev is null
                ? Results.Problem(title: "Event not found", detail: $"Event '{code}' does not exist.", statusCode: StatusCodes.Status404NotFound)
                : Results.Ok(new EventResponse(ev.Code, ev.Name, ev.StartsAt, ev.Capacity));
        });
    }
}
