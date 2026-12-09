namespace FunEvents.IntegrationTests;

[Collection(SystemCollection.Name)]
public class ConcurrencyTests(SystemFixture system)
{
    [Fact]
    public async Task Fifty_parallel_reservations_over_a_capacity_of_five_never_confirm_more_than_five()
    {
        const string eventCode = "TEATRO2026"; // capacity 5; only this test uses it
        const int attempts = 50;
        Assert.Equal(5, await system.Api.GetAvailabilityAsync(eventCode));

        var created = await Task.WhenAll(Enumerable.Range(0, attempts)
            .Select(i => system.Api.ReserveAsync(eventCode, i % 2 == 0 ? "U001" : "U002", 1)));
        Assert.All(created, c => Assert.Equal(System.Net.HttpStatusCode.Accepted, c.Response.StatusCode));

        var final = await Task.WhenAll(created.Select(c => system.Api.WaitForFinalStatusAsync(c.Body!.Id, TimeSpan.FromMinutes(3))));

        Assert.Equal(5, final.Count(r => r.Status == "Confirmed"));
        Assert.Equal(attempts - 5, final.Count(r => r.Status == "Rejected"));
        Assert.Equal(0, await system.Api.GetAvailabilityAsync(eventCode));

        // Same scenario, one step further: a late StockReserved for a Rejected reservation must not flip it.
        var rejected = final.First(r => r.Status == "Rejected");
        var messageId = Guid.NewGuid();
        await system.ExecuteAsync(system.ReservationsDb,
            $"INSERT INTO Outbox (Id, Destination, Type, Payload, CreatedAt, Attempts) VALUES ('{messageId}', 'reservations', 'StockReserved', '{{\"ReservationId\":\"{rejected.Id}\"}}', SYSUTCDATETIME(), 0)");
        await Eventually.TrueAsync(async () => await system.ScalarAsync(system.ReservationsDb, $"SELECT COUNT(*) FROM Inbox WHERE MessageId = '{messageId}'") == 1);

        var after = await system.Api.GetReservationAsync(rejected.Id);
        Assert.Equal("Rejected", after.Status);
        Assert.Equal(rejected.RejectionReason, after.RejectionReason);
    }
}
