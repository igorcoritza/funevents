using FunEvents.Contracts;
using FunEvents.Inventory.Api.Handlers;
using FunEvents.Inventory.Domain;
using FunEvents.UnitTests.Fakes;

namespace FunEvents.UnitTests;

/// <summary>
/// Handler behaviour without a database or a broker. Delivering a message twice must be harmless
/// (see docs/idempotency.md): that is checked here in milliseconds, and end to end in the integration tests.
/// </summary>
public class ReservationRequestedHandlerTests
{
    private readonly FakeInventoryRepository _inventory = new();
    private readonly FakeOutbox _outbox = new();
    private readonly ReservationRequestedHandler _handler;

    public ReservationRequestedHandlerTests()
    {
        _inventory.Stocks.Add(EventStock.Create("ROCK2026", 10));
        _handler = new ReservationRequestedHandler(_inventory, _outbox);
    }

    private Task Handle(Guid id, int quantity, string code = "ROCK2026") =>
        _handler.HandleAsync(new ReservationRequested(id, code, quantity), CancellationToken.None);

    [Fact]
    public async Task Grants_the_tickets_and_replies_StockReserved_through_the_outbox()
    {
        var id = Guid.NewGuid();

        await Handle(id, 3);

        Assert.Equal(7, _inventory.Stocks[0].Available);
        Assert.True(_inventory.Holds.Single().Granted);
        var reply = Assert.Single(_outbox.Sent);
        Assert.Equal("reservations", reply.Destination);
        Assert.Equal(id, Assert.IsType<StockReserved>(reply.Message).ReservationId);
    }

    [Fact]
    public async Task Rejects_when_there_are_not_enough_tickets_and_keeps_the_stock()
    {
        await Handle(Guid.NewGuid(), 11);

        Assert.Equal(10, _inventory.Stocks[0].Available);
        Assert.False(_inventory.Holds.Single().Granted);
        Assert.Equal("Not enough tickets", _outbox.Of<StockRejected>().Single().Reason);
    }

    [Fact]
    public async Task Rejects_an_unknown_event()
    {
        await Handle(Guid.NewGuid(), 1, "NOPE");

        Assert.Equal("Unknown event in inventory", _outbox.Of<StockRejected>().Single().Reason);
    }

    [Fact]
    public async Task Rejects_an_invalid_quantity()
    {
        await Handle(Guid.NewGuid(), 0);

        Assert.Equal("Invalid quantity", _outbox.Of<StockRejected>().Single().Reason);
        Assert.Equal(10, _inventory.Stocks[0].Available);
    }

    [Fact]
    public async Task Is_idempotent_the_same_reservation_never_deducts_or_replies_twice()
    {
        var id = Guid.NewGuid();

        await Handle(id, 3);
        await Handle(id, 3);
        await Handle(id, 3);

        Assert.Equal(7, _inventory.Stocks[0].Available);
        Assert.Single(_inventory.Holds);
        Assert.Single(_outbox.Sent);
    }

    [Fact]
    public async Task Is_case_insensitive_on_the_event_code()
    {
        await Handle(Guid.NewGuid(), 2, " rock2026 ");

        Assert.Equal(8, _inventory.Stocks[0].Available);
    }
}

public class ReservationFailedHandlerTests
{
    private readonly FakeInventoryRepository _inventory = new();
    private readonly FakeOutbox _outbox = new();

    public ReservationFailedHandlerTests() => _inventory.Stocks.Add(EventStock.Create("ROCK2026", 10));

    private Task Request(Guid id, int quantity) =>
        new ReservationRequestedHandler(_inventory, _outbox).HandleAsync(new ReservationRequested(id, "ROCK2026", quantity), CancellationToken.None);

    private Task Fail(Guid id, int quantity) =>
        new ReservationFailedHandler(_inventory).HandleAsync(new ReservationFailed(id, "ROCK2026", quantity), CancellationToken.None);

    [Fact]
    public async Task Gives_the_tickets_back_when_they_were_held()
    {
        var id = Guid.NewGuid();
        await Request(id, 4);
        Assert.Equal(6, _inventory.Stocks[0].Available);

        await Fail(id, 4);

        Assert.Equal(10, _inventory.Stocks[0].Available);
    }

    [Fact]
    public async Task Is_idempotent_tickets_are_returned_only_once()
    {
        var id = Guid.NewGuid();
        await Request(id, 4);

        await Fail(id, 4);
        await Fail(id, 4);
        await Fail(id, 4);

        Assert.Equal(10, _inventory.Stocks[0].Available);
    }

    [Fact]
    public async Task Failure_before_the_request_makes_the_late_request_a_no_op()
    {
        var id = Guid.NewGuid();

        await Fail(id, 4);   // the failure overtakes the request
        await Request(id, 4);  // the request finally arrives

        Assert.Equal(10, _inventory.Stocks[0].Available);
        Assert.False(_inventory.Holds.Single().Granted);
        Assert.Empty(_outbox.Sent); // and no reply is sent for it
    }

    [Fact]
    public async Task Failing_a_reservation_that_was_rejected_for_lack_of_stock_changes_nothing()
    {
        var id = Guid.NewGuid();
        await Request(id, 11); // rejected: not enough tickets

        await Fail(id, 11);

        Assert.Equal(10, _inventory.Stocks[0].Available);
    }
}
