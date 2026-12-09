using FunEvents.Contracts;
using FunEvents.Reservations.Api.Handlers;
using FunEvents.Reservations.Domain;
using FunEvents.UnitTests.Fakes;

namespace FunEvents.UnitTests;

public class StockHandlersTests
{
    private readonly FakeReservationRepository _reservations = new();
    private readonly Reservation _reservation;

    public StockHandlersTests()
    {
        var now = DateTime.UtcNow;
        _reservation = Reservation.Create("ROCK2026", "U001", 2, now.AddDays(10), now);
        _reservations.Reservations.Add(_reservation);
    }

    private Task Reserved(Guid id) => new StockReservedHandler(_reservations).HandleAsync(new StockReserved(id), CancellationToken.None);
    private Task Rejected(Guid id, string reason = "Not enough tickets") => new StockRejectedHandler(_reservations).HandleAsync(new StockRejected(id, reason), CancellationToken.None);

    [Fact]
    public async Task StockReserved_confirms_the_reservation()
    {
        await Reserved(_reservation.Id);

        Assert.Equal(ReservationStatus.Confirmed, _reservation.Status);
    }

    [Fact]
    public async Task StockRejected_rejects_the_reservation_with_the_reason()
    {
        await Rejected(_reservation.Id, "Not enough tickets");

        Assert.Equal(ReservationStatus.Rejected, _reservation.Status);
        Assert.Equal("Not enough tickets", _reservation.RejectionReason);
    }

    [Fact]
    public async Task Repeated_StockReserved_changes_nothing()
    {
        await Reserved(_reservation.Id);
        await Reserved(_reservation.Id);

        Assert.Equal(ReservationStatus.Confirmed, _reservation.Status);
    }

    [Fact]
    public async Task A_late_StockReserved_does_not_flip_a_rejected_reservation()
    {
        await Rejected(_reservation.Id);
        await Reserved(_reservation.Id);

        Assert.Equal(ReservationStatus.Rejected, _reservation.Status);
    }

    [Fact]
    public async Task A_late_StockRejected_does_not_flip_a_confirmed_reservation()
    {
        await Reserved(_reservation.Id);
        await Rejected(_reservation.Id);

        Assert.Equal(ReservationStatus.Confirmed, _reservation.Status);
    }

    [Fact]
    public async Task Messages_for_an_unknown_reservation_are_ignored_without_failing()
    {
        await Reserved(Guid.NewGuid());
        await Rejected(Guid.NewGuid());

        Assert.Equal(ReservationStatus.Pending, _reservation.Status);
    }
}

/// <summary>What happens to a reservation when one of its messages is found in a dead-letter queue.</summary>
public class DeadLetterPolicyTests
{
    private readonly FakeReservationRepository _reservations = new();
    private readonly FakeOutbox _outbox = new();
    private readonly Reservation _reservation;

    public DeadLetterPolicyTests()
    {
        var now = DateTime.UtcNow;
        _reservation = Reservation.Create("rock2026", "U001", 3, now.AddDays(10), now);
        _reservations.Reservations.Add(_reservation);
    }

    private static string Body(Guid id) => $"{{\"ReservationId\":\"{id}\",\"EventCode\":null,\"Quantity\":3}}";

    private readonly FakeParkedMessageRepository _parked = new();

    private Task<DeadLetterPolicy.Outcome> Apply(string? subject, string body, string messageId = "m-1") =>
        DeadLetterPolicy.ApplyAsync(new DeadLetterPolicy.Message(messageId, "inventory", subject, body, "MaxDeliveryCountExceeded"),
            _reservations, _parked, _outbox, CancellationToken.None);

    [Theory]
    [InlineData("ReservationRequested")]
    [InlineData("StockReserved")]
    [InlineData("StockRejected")]
    public async Task A_dead_lettered_message_of_the_flow_rejects_the_pending_reservation_and_tells_Inventory(string subject)
    {
        var outcome = await Apply(subject, Body(_reservation.Id));

        Assert.Equal(DeadLetterPolicy.Outcome.Handled, outcome);
        Assert.Equal(ReservationStatus.Rejected, _reservation.Status);
        Assert.Equal(DeadLetterPolicy.FailedReason, _reservation.RejectionReason);
        var sent = Assert.Single(_outbox.Sent);
        Assert.Equal("inventory", sent.Destination);
        Assert.Equal(new ReservationFailed(_reservation.Id, "ROCK2026", 3), sent.Message);
    }

    [Fact]
    public async Task Handling_the_same_dead_letter_twice_notifies_Inventory_once()
    {
        await Apply("ReservationRequested", Body(_reservation.Id));
        var outcome = await Apply("ReservationRequested", Body(_reservation.Id));

        Assert.Equal(DeadLetterPolicy.Outcome.Handled, outcome); // so it is completed and leaves the DLQ
        Assert.Single(_outbox.Sent);
    }

    [Fact]
    public async Task An_already_confirmed_reservation_is_left_alone()
    {
        _reservation.Confirm();

        var outcome = await Apply("StockRejected", Body(_reservation.Id));

        Assert.Equal(DeadLetterPolicy.Outcome.Handled, outcome);
        Assert.Equal(ReservationStatus.Confirmed, _reservation.Status);
        Assert.Empty(_outbox.Sent);
    }

    [Fact]
    public async Task A_message_for_an_unknown_reservation_is_handled_without_effects()
    {
        var outcome = await Apply("ReservationRequested", Body(Guid.NewGuid()));

        Assert.Equal(DeadLetterPolicy.Outcome.Handled, outcome);
        Assert.Empty(_outbox.Sent);
    }

    [Theory]
    [InlineData("ReservationFailed", "{\"ReservationId\":\"00000000-0000-0000-0000-000000000001\"}")] // not a message of the flow
    [InlineData(null, "{}")]
    [InlineData("ReservationRequested", "not json")]
    [InlineData("ReservationRequested", "{\"Quantity\":1}")]                         // no ReservationId
    [InlineData("ReservationRequested", "{\"ReservationId\":\"nope\"}")]            // not a Guid
    public async Task Messages_it_does_not_understand_are_parked_with_everything_needed_to_investigate(string? subject, string body)
    {
        var outcome = await Apply(subject, body, "m-42");

        Assert.Equal(DeadLetterPolicy.Outcome.Parked, outcome);
        var parked = Assert.Single(_parked.Messages);
        Assert.Equal("m-42", parked.MessageId);
        Assert.Equal("inventory", parked.Queue);
        Assert.Equal(subject, parked.Subject);
        Assert.Equal(body, parked.Body);
        Assert.Equal("MaxDeliveryCountExceeded", parked.DeadLetterReason);
        Assert.Equal(ReservationStatus.Pending, _reservation.Status); // the reservation is not touched
        Assert.Empty(_outbox.Sent);
    }

    [Fact]
    public async Task Parking_the_same_message_twice_stores_it_once()
    {
        await Apply("Mystery", "{}", "m-7");
        await Apply("Mystery", "{}", "m-7"); // redelivered after a crash before completing it

        Assert.Single(_parked.Messages);
    }

    [Fact]
    public async Task Messages_of_the_flow_are_not_parked()
    {
        await Apply("ReservationRequested", Body(_reservation.Id));

        Assert.Empty(_parked.Messages);
    }
}
