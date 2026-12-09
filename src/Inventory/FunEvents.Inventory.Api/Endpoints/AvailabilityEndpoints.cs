using FunEvents.Contracts;
using FunEvents.Inventory.Domain;

namespace FunEvents.Inventory.Api.Endpoints;

public static class AvailabilityEndpoints
{
    public static void MapAvailabilityEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/v1/events/{code}/availability", async (string code, IInventoryRepository inventory, CancellationToken ct) =>
        {
            var normalized = code.Trim().ToUpperInvariant();
            var stock = await inventory.GetStockAsync(normalized, ct);

            return stock is null
                ? Results.Problem(title: "Event not found", detail: $"There is no inventory for '{code}'.", statusCode: StatusCodes.Status404NotFound)
                : Results.Ok(new AvailabilityResponse(stock.EventCode, stock.Available));
        });
    }
}
