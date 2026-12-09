namespace FunEvents.IntegrationTests;

/// <summary>
/// Queue consumers must be idempotent (see docs/idempotencia.md). These tests inject messages straight into
/// a service's outbox, exactly as the service itself would, and check the effect of delivering them twice.
/// </summary>
[Collection(SystemCollection.Name)]
public class IdempotencyTests(SystemFixture system)
{
    private Task InsertOutboxAsync(string db, Guid messageId, string queue, string type, string payload) =>
        system.ExecuteAsync(db,
            $"INSERT INTO Outbox (Id, Destination, Type, Payload, CreatedAt, Attempts) VALUES ('{messageId}', '{queue}', '{type}', '{payload}', SYSUTCDATETIME(), 0)");

    private Task WaitForInboxAsync(string db, params Guid[] messageIds) =>
        Eventually.TrueAsync(async () =>
            await system.ScalarAsync(db, $"SELECT COUNT(*) FROM Inbox WHERE MessageId IN ({string.Join(",", messageIds.Select(i => $"'{i}'"))})") == messageIds.Length);

    private static string RequestPayload(Guid reservationId, int quantity) =>
        $"{{\"ReservationId\":\"{reservationId}\",\"EventCode\":\"ROCK2026\",\"Quantity\":{quantity}}}";

    [Fact]
    public async Task Same_reservation_in_two_messages_with_different_MessageId_deducts_stock_once()
    {
        var before = await system.Api.GetAvailabilityAsync("ROCK2026");
        var reservationId = Guid.NewGuid();
        var (first, second) = (Guid.NewGuid(), Guid.NewGuid());

        await InsertOutboxAsync(system.InventoryDb, first, "inventory", "ReservationRequested", RequestPayload(reservationId, 3));
        await InsertOutboxAsync(system.InventoryDb, second, "inventory", "ReservationRequested", RequestPayload(reservationId, 3));
        await WaitForInboxAsync(system.InventoryDb, first, second);

        Assert.Equal(before - 3, await system.Api.GetAvailabilityAsync("ROCK2026"));
        Assert.Equal(1, await system.ScalarAsync(system.InventoryDb, $"SELECT COUNT(*) FROM StockHolds WHERE ReservationId = '{reservationId}'"));
        Assert.Equal(1, await system.ScalarAsync(system.InventoryDb, $"SELECT COUNT(*) FROM Outbox WHERE Type = 'StockReserved' AND Payload LIKE '%{reservationId}%'"));
    }

    [Fact]
    public async Task Same_message_delivered_twice_is_processed_once()
    {
        var before = await system.Api.GetAvailabilityAsync("ROCK2026");
        var messageId = Guid.NewGuid();
        var reservationId = Guid.NewGuid();

        await InsertOutboxAsync(system.InventoryDb, messageId, "inventory", "ReservationRequested", RequestPayload(reservationId, 1));
        await WaitForInboxAsync(system.InventoryDb, messageId);
        await Eventually.TrueAsync(async () => await system.ScalarAsync(system.InventoryDb, $"SELECT COUNT(*) FROM Outbox WHERE Id = '{messageId}' AND ProcessedAt IS NOT NULL") == 1);

        // Make the relay publish the very same message (same MessageId) again, as if it had died before marking it.
        await system.ExecuteAsync(system.InventoryDb, $"UPDATE Outbox SET ProcessedAt = NULL, LockedUntil = NULL WHERE Id = '{messageId}'");

        // A sentinel message queued behind the repeated one: once it is processed, the repeat has been consumed too.
        var sentinelId = Guid.NewGuid();
        await InsertOutboxAsync(system.InventoryDb, sentinelId, "inventory", "ReservationRequested", RequestPayload(Guid.NewGuid(), 1));
        await WaitForInboxAsync(system.InventoryDb, sentinelId);
        await Eventually.TrueAsync(async () => await system.ScalarAsync(system.InventoryDb, $"SELECT COUNT(*) FROM Outbox WHERE Id = '{messageId}' AND ProcessedAt IS NOT NULL") == 1); // republished

        Assert.Equal(before - 2, await system.Api.GetAvailabilityAsync("ROCK2026")); // the original + the sentinel, not the repeat
        Assert.Equal(1, await system.ScalarAsync(system.InventoryDb, $"SELECT COUNT(*) FROM Inbox WHERE MessageId = '{messageId}'"));
        Assert.Equal(1, await system.ScalarAsync(system.InventoryDb, $"SELECT COUNT(*) FROM Outbox WHERE Type = 'StockReserved' AND Payload LIKE '%{reservationId}%'"));
    }

    [Fact]
    public async Task Late_or_duplicated_results_do_not_change_a_resolved_reservation()
    {
        var (_, body) = await system.Api.ReserveAsync("ROCK2026", "U001", 1);
        var confirmed = await system.Api.WaitForFinalStatusAsync(body!.Id);
        Assert.Equal("Confirmed", confirmed.Status);

        var (lateRejection, duplicateConfirmation, unknownReservation) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await InsertOutboxAsync(system.ReservationsDb, lateRejection, "reservations", "StockRejected", $"{{\"ReservationId\":\"{confirmed.Id}\",\"Reason\":\"late\"}}");
        await InsertOutboxAsync(system.ReservationsDb, duplicateConfirmation, "reservations", "StockReserved", $"{{\"ReservationId\":\"{confirmed.Id}\"}}");
        await InsertOutboxAsync(system.ReservationsDb, unknownReservation, "reservations", "StockReserved", $"{{\"ReservationId\":\"{Guid.NewGuid()}\"}}");
        await WaitForInboxAsync(system.ReservationsDb, lateRejection, duplicateConfirmation, unknownReservation);

        var after = await system.Api.GetReservationAsync(confirmed.Id);
        Assert.Equal("Confirmed", after.Status);
        Assert.Null(after.RejectionReason);
    }
}
