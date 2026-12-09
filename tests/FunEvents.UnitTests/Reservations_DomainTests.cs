using FunEvents.Reservations.Domain;

namespace FunEvents.UnitTests;

public class ReservationTests
{
    private static readonly DateTime Now = new(2030, 6, 1, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Future = Now.AddDays(30);

    private static Reservation New(int quantity = 2) => Reservation.Create("rock2026", " u001 ", quantity, Future, Now);

    [Fact]
    public void Create_starts_Pending_with_normalized_codes()
    {
        var r = New();

        Assert.Equal(ReservationStatus.Pending, r.Status);
        Assert.Equal("ROCK2026", r.EventCode);
        Assert.Equal("U001", r.BuyerCode);
        Assert.Equal(2, r.Quantity);
        Assert.Equal(Now, r.CreatedAt);
        Assert.NotEqual(Guid.Empty, r.Id);
        Assert.Null(r.RejectionReason);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(Reservation.MaxQuantity + 1)]
    public void Create_rejects_quantities_outside_the_allowed_range(int quantity) =>
        Assert.Throws<DomainException>(() => New(quantity));

    [Theory]
    [InlineData(1)]
    [InlineData(Reservation.MaxQuantity)]
    public void Create_accepts_the_limits_of_the_range(int quantity) =>
        Assert.Equal(quantity, New(quantity).Quantity);

    [Fact]
    public void Create_rejects_an_event_that_already_started() =>
        Assert.Throws<DomainException>(() => Reservation.Create("X", "U", 1, Now.AddMinutes(-1), Now));

    [Fact]
    public void Create_rejects_an_event_that_starts_right_now() =>
        Assert.Throws<DomainException>(() => Reservation.Create("X", "U", 1, Now, Now));

    [Fact]
    public void HasStarted_is_true_only_from_the_start_time_on()
    {
        Assert.False(Reservation.HasStarted(Now.AddSeconds(1), Now));
        Assert.True(Reservation.HasStarted(Now, Now));
        Assert.True(Reservation.HasStarted(Now.AddSeconds(-1), Now));
    }

    [Fact]
    public void Confirm_moves_Pending_to_Confirmed()
    {
        var r = New();

        Assert.True(r.Confirm());
        Assert.Equal(ReservationStatus.Confirmed, r.Status);
    }

    [Fact]
    public void Confirm_is_idempotent()
    {
        var r = New();
        r.Confirm();

        Assert.False(r.Confirm());
        Assert.Equal(ReservationStatus.Confirmed, r.Status);
    }

    [Fact]
    public void Reject_moves_Pending_to_Rejected_with_the_reason()
    {
        var r = New();

        Assert.True(r.Reject("Not enough tickets"));
        Assert.Equal(ReservationStatus.Rejected, r.Status);
        Assert.Equal("Not enough tickets", r.RejectionReason);
    }

    [Fact]
    public void A_rejected_reservation_can_not_be_confirmed_by_a_late_message()
    {
        var r = New();
        r.Reject("Not enough tickets");

        Assert.False(r.Confirm());
        Assert.Equal(ReservationStatus.Rejected, r.Status);
    }

    [Fact]
    public void A_confirmed_reservation_can_not_be_rejected_by_a_late_message()
    {
        var r = New();
        r.Confirm();

        Assert.False(r.Reject("Not enough tickets"));
        Assert.Equal(ReservationStatus.Confirmed, r.Status);
        Assert.Null(r.RejectionReason);
    }

    [Fact]
    public void Reject_keeps_the_first_reason()
    {
        var r = New();
        r.Reject("first");

        Assert.False(r.Reject("second"));
        Assert.Equal("first", r.RejectionReason);
    }
}

public class BuyerTests
{
    [Fact]
    public void Create_normalizes_code_and_name()
    {
        var b = Buyer.Create(" u001 ", "  Ana Garcia ");

        Assert.Equal("U001", b.Code);
        Assert.Equal("Ana Garcia", b.Name);
    }
}
