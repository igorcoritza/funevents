using FunEvents.Inventory.Domain;

namespace FunEvents.UnitTests;

public class EventStockTests
{
    [Fact]
    public void Create_normalizes_the_event_code() =>
        Assert.Equal("ROCK2026", EventStock.Create(" rock2026 ", 10).EventCode);

    [Fact]
    public void Create_rejects_negative_capacity() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => EventStock.Create("X", -1));

    [Fact]
    public void TryReserve_deducts_when_there_are_enough_tickets()
    {
        var stock = EventStock.Create("X", 10);

        Assert.True(stock.TryReserve(4));
        Assert.Equal(6, stock.Available);
    }

    [Fact]
    public void TryReserve_can_take_exactly_the_remaining_tickets()
    {
        var stock = EventStock.Create("X", 3);

        Assert.True(stock.TryReserve(3));
        Assert.Equal(0, stock.Available);
    }

    [Theory]
    [InlineData(6)]
    [InlineData(100)]
    public void TryReserve_never_lets_Available_go_negative(int quantity)
    {
        var stock = EventStock.Create("X", 5);

        Assert.False(stock.TryReserve(quantity));
        Assert.Equal(5, stock.Available);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void TryReserve_rejects_non_positive_quantities(int quantity)
    {
        var stock = EventStock.Create("X", 5);

        Assert.False(stock.TryReserve(quantity));
        Assert.Equal(5, stock.Available);
    }

    [Fact]
    public void Release_gives_tickets_back()
    {
        var stock = EventStock.Create("X", 5);
        stock.TryReserve(3);

        stock.Release(3);

        Assert.Equal(5, stock.Available);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public void Release_ignores_non_positive_quantities(int quantity)
    {
        var stock = EventStock.Create("X", 5);

        stock.Release(quantity);

        Assert.Equal(5, stock.Available);
    }
}

public class StockHoldTests
{
    [Fact]
    public void Release_of_a_granted_hold_succeeds_only_once()
    {
        var hold = StockHold.Create(Guid.NewGuid(), "X", 2, granted: true);

        Assert.True(hold.Release());
        Assert.False(hold.Granted);
        Assert.False(hold.Release()); // idempotent: the tickets are returned to the stock only once
    }

    [Fact]
    public void Release_of_a_hold_that_was_never_granted_does_nothing()
    {
        var hold = StockHold.Create(Guid.NewGuid(), "X", 2, granted: false);

        Assert.False(hold.Release());
    }
}
