using System.Net;

namespace FunEvents.Reservations.Api.Clients;

/// <summary>
/// Única llamada síncrona entre servicios: comprobar que el evento existe en Catalog.
/// La dirección "https+http://catalog" la resuelve Aspire (service discovery); el cliente ya lleva
/// reintentos y circuit breaker de ServiceDefaults.
/// </summary>
public class CatalogClient(HttpClient http)
{
    public async Task<bool> EventExistsAsync(string code, CancellationToken ct)
    {
        using var response = await http.GetAsync($"/v1/events/{Uri.EscapeDataString(code)}", ct);
        if (response.StatusCode == HttpStatusCode.NotFound) return false;
        response.EnsureSuccessStatusCode();
        return true;
    }
}
