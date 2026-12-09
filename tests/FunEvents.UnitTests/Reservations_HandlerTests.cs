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

    private Task<DeadLetterPolicy.Outcome> Apply(string? subject, string body) =>
        DeadLetterPolicy.ApplyAsync(subject, body, _reservations, _outbox, CancellationToken.None);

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
    public async Task Messages_it_does_not_understand_are_ignored_and_stay_in_the_DLQ(string? subject, string body)
    {
        var outcome = await Apply(subject, body);

        Assert.Equal(DeadLetterPolicy.Outcome.Ignored, outcome);
        Assert.Equal(ReservationStatus.Pending, _reservation.Status);
        Assert.Empty(_outbox.Sent);
    }
}
