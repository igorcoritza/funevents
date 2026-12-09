using System.Net.Http.Json;
using System.Text.Json;
using FunEvents.Contracts;

// FunEvents console client: books tickets for an event through the gateway.
//   dotnet run --project src/FunEvents.Console -- --event ROCK2026 --user U001 --qty 2 [--api http://localhost:5080]
// Exit codes: 0 = confirmed, 1 = rejected, 2 = error (usage, network, server or timeout).

var options = Options.Parse(args);
if (options is null)
{
    Console.Error.WriteLine("Usage: --event <code> --user <code> --qty <1-10> [--api <url>]");
    Console.Error.WriteLine("  --api defaults to the FUNEVENTS_API variable or http://localhost:5080");
    return 2;
}

using var http = new HttpClient { BaseAddress = new Uri(options.Api), Timeout = TimeSpan.FromSeconds(10) };

// Start a W3C trace here: the id is the correlation id of the whole operation. Every service, the outbox, the queues
// and the logs carry it, so searching it in the Aspire dashboard shows the request and all the asynchronous work.
var traceId = System.Diagnostics.ActivityTraceId.CreateRandom();
http.DefaultRequestHeaders.Add("traceparent", $"00-{traceId}-{System.Diagnostics.ActivitySpanId.CreateRandom()}-01");

try
{
    Console.WriteLine($"Trace id (correlation id): {traceId}");
    Console.WriteLine($"Booking {options.Quantity} ticket(s) for event {options.Event} for {options.User}...");

    using var post = await http.PostAsJsonAsync(
        $"/v1/events/{Uri.EscapeDataString(options.Event)}/reservations",
        new CreateReservationRequest(options.User, options.Quantity));

    if (post.StatusCode != System.Net.HttpStatusCode.Accepted)
        return await FailAsync(post);

    var reservation = (await post.Content.ReadFromJsonAsync<ReservationResponse>())!;
    Console.WriteLine($"Reservation {reservation.Id} received (status: {reservation.Status}). Waiting for confirmation...");

    // Confirmation is asynchronous (Inventory): poll until the reservation is no longer Pending.
    var deadline = DateTime.UtcNow.AddSeconds(options.TimeoutSeconds);
    while (reservation.Status == "Pending")
    {
        if (DateTime.UtcNow >= deadline)
        {
            Console.Error.WriteLine($"Still pending after {options.TimeoutSeconds} s. Check GET /v1/reservations/{reservation.Id} later.");
            return 2;
        }

        await Task.Delay(TimeSpan.FromSeconds(1));
        using var get = await http.GetAsync($"/v1/reservations/{reservation.Id}");
        if (!get.IsSuccessStatusCode) return await FailAsync(get);
        reservation = (await get.Content.ReadFromJsonAsync<ReservationResponse>())!;
    }

    if (reservation.Status == "Confirmed")
    {
        Console.WriteLine($"CONFIRMED: {reservation.Quantity} ticket(s) for {reservation.EventCode} for {reservation.UserCode}. Reservation {reservation.Id}");
        return 0;
    }

    Console.Error.WriteLine($"REJECTED: {reservation.RejectionReason}. Reservation {reservation.Id}");
    return 1;
}
catch (HttpRequestException)
{
    Console.Error.WriteLine($"Could not connect to {options.Api}. Is the system (AppHost) running and is the URL (--api) correct?");
    return 2;
}
catch (TaskCanceledException)
{
    Console.Error.WriteLine($"Timed out talking to {options.Api}.");
    return 2;
}

// Turns an error response (ProblemDetails) into a readable message.
static async Task<int> FailAsync(HttpResponseMessage response)
{
    string? title = null, detail = null;
    try
    {
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        title = problem.TryGetProperty("title", out var t) ? t.GetString() : null;
        detail = problem.TryGetProperty("detail", out var d) ? d.GetString() : null;
    }
    catch (Exception) { /* the body was not ProblemDetails */ }

    Console.Error.WriteLine($"Error {(int)response.StatusCode}: {title ?? response.ReasonPhrase}{(detail is null ? "" : $" - {detail}")}");
    return 2;
}

record Options(string Event, string User, int Quantity, string Api, int TimeoutSeconds)
{
    public static Options? Parse(string[] args)
    {
        string? ev = null, user = null, api = null;
        int? qty = null;
        for (var i = 0; i < args.Length; i += 2)
        {
            if (i + 1 >= args.Length) return null;
            switch (args[i])
            {
                case "--event": ev = args[i + 1]; break;
                case "--user": user = args[i + 1]; break;
                case "--qty": if (!int.TryParse(args[i + 1], out var q)) return null; qty = q; break;
                case "--api": api = args[i + 1]; break;
                default: return null;
            }
        }
        if (string.IsNullOrWhiteSpace(ev) || string.IsNullOrWhiteSpace(user) || qty is null) return null;

        api ??= Environment.GetEnvironmentVariable("FUNEVENTS_API") ?? "http://localhost:5080";
        return Uri.TryCreate(api, UriKind.Absolute, out _) ? new Options(ev, user, qty.Value, api, TimeoutSeconds: 30) : null;
    }
}
