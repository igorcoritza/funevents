using FunEvents.Catalog.Domain;

namespace FunEvents.UnitTests;

public class EventTests
{
    private static readonly DateTime Starts = new(2030, 1, 1, 20, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Create_normalizes_code_and_name()
    {
        var ev = Event.Create("  rock2026 ", "  Rock Festival ", Starts, 100);

        Assert.Equal("ROCK2026", ev.Code);
        Assert.Equal("Rock Festival", ev.Name);
        Assert.Equal(100, ev.Capacity);
        Assert.Equal(Starts, ev.StartsAt);
    }

    [Theory]
    [InlineData("", "Name", 10)]
    [InlineData("   ", "Name", 10)]
    [InlineData("CODE", "", 10)]
    [InlineData("CODE", "  ", 10)]
    [InlineData("CODE", "Name", 0)]
    [InlineData("CODE", "Name", -5)]
    public void Create_rejects_invalid_data(string code, string name, int capacity) =>
        Assert.Throws<DomainException>(() => Event.Create(code, name, Starts, capacity));
}
