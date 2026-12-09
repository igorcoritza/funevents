namespace FunEvents.IntegrationTests;

/// <summary>One trace id (the correlation id) must follow a reservation through every service and queue.</summary>
[Collection(SystemCollection.Name)]
public class TracingTests(SystemFixture system)
{
    [Fact]
    public async Task Trace_id_of_the_request_is_kept_in_every_asynchronous_hop()
    {
        var traceId = System.Diagnostics.ActivityTraceId.CreateRandom().ToString();
        var traceParent = $"00-{traceId}-{System.Diagnostics.ActivitySpanId.CreateRandom()}-01";

        var (_, body) = await system.Api.ReserveAsync("ROCK2026", "U001", 1, traceParent);
        var final = await system.Api.WaitForFinalStatusAsync(body!.Id);
        Assert.Equal("Confirmed", final.Status);

        // Hop 1: Reservations -> ReservationRequested. Hop 2: Inventory -> StockReserved (created while consuming hop 1).
        var like = $"00-{traceId}-%";
        Assert.Equal(1, await system.ScalarAsync(system.ReservationsDb, $"SELECT COUNT(*) FROM Outbox WHERE Type = 'ReservationRequested' AND TraceParent LIKE '{like}'"));
        Assert.Equal(1, await system.ScalarAsync(system.InventoryDb, $"SELECT COUNT(*) FROM Outbox WHERE Type = 'StockReserved' AND TraceParent LIKE '{like}'"));
    }
}
