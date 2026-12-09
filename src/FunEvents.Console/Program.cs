using System.Net.Http.Json;
using System.Text.Json;
using FunEvents.Contracts;

// Cliente de consola de FunEvents: reserva entradas de un evento a través del gateway.
//   dotnet run --project src/FunEvents.Console -- --event ROCK2026 --user U001 --qty 2 [--api http://localhost:5080]
// Códigos de salida: 0 = confirmada, 1 = rechazada, 2 = error (uso, red, servidor o tiempo agotado).

var options = Options.Parse(args);
if (options is null)
{
    Console.Error.WriteLine("Uso: --event <código> --user <código> --qty <1-10> [--api <url>]");
    Console.Error.WriteLine("  --api por defecto: variable FUNEVENTS_API o http://localhost:5080");
    return 2;
}

using var http = new HttpClient { BaseAddress = new Uri(options.Api), Timeout = TimeSpan.FromSeconds(10) };

try
{
    Console.WriteLine($"Reservando {options.Quantity} entrada(s) del evento {options.Event} para {options.User}...");

    using var post = await http.PostAsJsonAsync(
        $"/v1/events/{Uri.EscapeDataString(options.Event)}/reservations",
        new CreateReservationRequest(options.User, options.Quantity));

    if (post.StatusCode != System.Net.HttpStatusCode.Accepted)
        return await FailAsync(post);

    var reservation = (await post.Content.ReadFromJsonAsync<ReservationResponse>())!;
    Console.WriteLine($"Reserva {reservation.Id} recibida (estado: {reservation.Status}). Esperando confirmación...");

    // La confirmación es asíncrona (Inventory): se consulta hasta que deje de estar Pending.
    var deadline = DateTime.UtcNow.AddSeconds(options.TimeoutSeconds);
    while (reservation.Status == "Pending")
    {
        if (DateTime.UtcNow >= deadline)
        {
            Console.Error.WriteLine($"Sigue pendiente tras {options.TimeoutSeconds} s. Consulta GET /v1/reservations/{reservation.Id} más tarde.");
            return 2;
        }

        await Task.Delay(TimeSpan.FromSeconds(1));
        using var get = await http.GetAsync($"/v1/reservations/{reservation.Id}");
        if (!get.IsSuccessStatusCode) return await FailAsync(get);
        reservation = (await get.Content.ReadFromJsonAsync<ReservationResponse>())!;
    }

    if (reservation.Status == "Confirmed")
    {
        Console.WriteLine($"CONFIRMADA: {reservation.Quantity} entrada(s) de {reservation.EventCode} para {reservation.UserCode}. Reserva {reservation.Id}");
        return 0;
    }

    Console.Error.WriteLine($"RECHAZADA: {reservation.RejectionReason}. Reserva {reservation.Id}");
    return 1;
}
catch (HttpRequestException)
{
    Console.Error.WriteLine($"No se pudo conectar con {options.Api}. ¿Está arrancado el sistema (AppHost) y es correcta la URL (--api)?");
    return 2;
}
catch (TaskCanceledException)
{
    Console.Error.WriteLine($"Tiempo de espera agotado hablando con {options.Api}.");
    return 2;
}

// Convierte una respuesta de error (ProblemDetails) en un mensaje legible.
static async Task<int> FailAsync(HttpResponseMessage response)
{
    string? title = null, detail = null;
    try
    {
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        title = problem.TryGetProperty("title", out var t) ? t.GetString() : null;
        detail = problem.TryGetProperty("detail", out var d) ? d.GetString() : null;
    }
    catch (Exception) { /* el cuerpo no era ProblemDetails */ }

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
