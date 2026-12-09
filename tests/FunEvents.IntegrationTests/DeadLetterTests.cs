namespace FunEvents.IntegrationTests;

/// <summary>A reservation must not stay Pending when its message can never be processed (it ends in the dead-letter queue).</summary>
[Collection(SystemCollection.Name)]
public class DeadLetterTests(SystemFixture system)
{
    private Task InsertOutboxAsync(string db, Guid messageId, string queue, string type, string payload) =>
        system.ExecuteAsync(db,
            $"INSERT INTO Outbox (Id, Destination, Type, Payload, CreatedAt, Attempts) VALUES ('{messageId}', '{queue}', '{type}', '{payload}', SYSUTCDATETIME(), 0)");

    [Fact]
    public async Task Poison_message_ends_in_the_dead_letter_queue_and_the_reservation_is_rejected()
    {
        var id = Guid.NewGuid();
        await system.ExecuteAsync(system.ReservationsDb,
            $"INSERT INTO Reservations (Id, EventCode, BuyerCode, Quantity, Status, CreatedAt) VALUES ('{id}', 'ROCK2026', 'U001', 1, 'Pending', SYSUTCDATETIME())");

        // A request Inventory can never process (null event code makes its handler throw). Service Bus redelivers it
        // until the delivery limit and moves it to the dead-letter queue, where the Reservations worker finds it.
        await InsertOutboxAsync(system.InventoryDb, Guid.NewGuid(), "inventory", "ReservationRequested",
            $"{{\"ReservationId\":\"{id}\",\"EventCode\":null,\"Quantity\":1}}");

        var final = await system.Api.WaitForFinalStatusAsync(id, TimeSpan.FromSeconds(120));

        Assert.Equal("Rejected", final.Status);
        Assert.Equal("Processing failed (message dead-lettered)", final.RejectionReason);
        Assert.Equal(1, await system.ScalarAsync(system.ReservationsDb, $"SELECT COUNT(*) FROM Outbox WHERE Type = 'ReservationFailed' AND Payload LIKE '%{id}%'"));

        // Inventory is told, and records that this reservation must never be granted.
        await Eventually.TrueAsync(async () =>
            await system.ScalarAsync(system.InventoryDb, $"SELECT COUNT(*) FROM StockHolds WHERE ReservationId = '{id}' AND Granted = 0") == 1);
    }

    [Fact]
    public async Task ReservationFailed_gives_the_tickets_back_exactly_once()
    {
        var before = await system.Api.GetAvailabilityAsync("ROCK2026");
        var id = Guid.NewGuid();
        var payload = $"{{\"ReservationId\":\"{id}\",\"EventCode\":\"ROCK2026\",\"Quantity\":4}}";

        await InsertOutboxAsync(system.InventoryDb, Guid.NewGuid(), "inventory", "ReservationRequested", payload);
        await Eventually.TrueAsync(async () => await system.Api.GetAvailabilityAsync("ROCK2026") == before - 4);

        // Delivered twice with different MessageIds: only the first one returns the tickets.
        var (first, second) = (Guid.NewGuid(), Guid.NewGuid());
        await InsertOutboxAsync(system.InventoryDb, first, "inventory", "ReservationFailed", payload);
        await InsertOutboxAsync(system.InventoryDb, second, "inventory", "ReservationFailed", payload);
        await Eventually.TrueAsync(async () =>
            await system.ScalarAsync(system.InventoryDb, $"SELECT COUNT(*) FROM Inbox WHERE MessageId IN ('{first}','{second}')") == 2);

        Assert.Equal(before, await system.Api.GetAvailabilityAsync("ROCK2026"));
    }

    [Fact]
    public async Task A_message_of_an_unknown_type_is_parked_and_does_not_loop()
    {
        // The Reservations consumer cannot route it (no handler), so Service Bus dead-letters it at once.
        var messageId = Guid.NewGuid();
        await InsertOutboxAsync(system.InventoryDb, messageId, "reservations", "MysteryMessage", "{\"Hello\":\"world\"}");

        await Eventually.TrueAsync(async () =>
            await system.ScalarAsync(system.ReservationsDb, $"SELECT COUNT(*) FROM ParkedMessages WHERE MessageId = '{messageId}' AND Subject = 'MysteryMessage' AND Queue = 'reservations'") == 1);

        // It left the dead-letter queue: after a few worker cycles it is still stored exactly once.
        await Task.Delay(TimeSpan.FromSeconds(12));
        Assert.Equal(1, await system.ScalarAsync(system.ReservationsDb, $"SELECT COUNT(*) FROM ParkedMessages WHERE MessageId = '{messageId}'"));
    }
}
