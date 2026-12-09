using System.Net;
using System.Net.Http.Json;
using FunEvents.Contracts;

namespace FunEvents.IntegrationTests;

[Collection(SystemCollection.Name)]
public class ReservationFlowTests(SystemFixture system)
{
    private ApiClient Api => system.Api;

    [Fact]
    public async Task Reservation_is_accepted_as_Pending_and_then_Confirmed_and_stock_is_deducted()
    {
        var before = await Api.GetAvailabilityAsync("ROCK2026");

        var (response, body) = await Api.ReserveAsync("ROCK2026", "U001", 2);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal($"/v1/reservations/{body!.Id}", response.Headers.Location!.OriginalString);
        Assert.Equal("Pending", body.Status);

        var final = await Api.WaitForFinalStatusAsync(body.Id);

        Assert.Equal("Confirmed", final.Status);
        Assert.Equal(before - 2, await Api.GetAvailabilityAsync("ROCK2026"));
    }

    [Fact]
    public async Task An_event_that_already_started_can_not_be_booked()
    {
        var (response, body) = await Api.ReserveAsync("ARCHIVED2025", "U001", 1);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Null(body);
    }

    [Fact]
    public async Task Codes_are_case_insensitive()
    {
        var (response, body) = await Api.ReserveAsync("rock2026", "u002", 1);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var final = await Api.WaitForFinalStatusAsync(body!.Id);
        Assert.Equal("Confirmed", final.Status);
        Assert.Equal("ROCK2026", final.EventCode);
        Assert.Equal("U002", final.UserCode);
    }

    [Theory]
    [InlineData("ROCK2026", "U001", 0, HttpStatusCode.BadRequest)]
    [InlineData("ROCK2026", "U001", 11, HttpStatusCode.BadRequest)]
    [InlineData("ROCK2026", "NOPE", 1, HttpStatusCode.NotFound)]
    [InlineData("NOEXISTE", "U001", 1, HttpStatusCode.NotFound)]
    public async Task Invalid_requests_are_rejected_with_a_problem_response(string eventCode, string userCode, int quantity, HttpStatusCode expected)
    {
        var before = await Api.GetAvailabilityAsync("ROCK2026");

        var (response, _) = await Api.ReserveAsync(eventCode, userCode, quantity);

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(before, await Api.GetAvailabilityAsync("ROCK2026")); // nothing was reserved
    }

    [Fact]
    public async Task Unknown_reservation_is_404()
    {
        Assert.Equal(HttpStatusCode.NotFound, await Api.GetReservationStatusAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task Catalog_and_inventory_are_reachable_through_the_gateway()
    {
        Assert.Equal(HttpStatusCode.OK, await Api.GetEventStatusAsync("ROCK2026"));
        Assert.Equal(HttpStatusCode.NotFound, await Api.GetEventStatusAsync("NOEXISTE"));
        Assert.NotNull(await Api.GetAvailabilityAsync("ROCK2026"));
        Assert.Null(await Api.GetAvailabilityAsync("NOEXISTE"));
    }
}
