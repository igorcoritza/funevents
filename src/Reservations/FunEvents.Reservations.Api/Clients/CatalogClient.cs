using System.Net;
using System.Net.Http.Json;
using FunEvents.Contracts;

namespace FunEvents.Reservations.Api.Clients;

/// <summary>
/// The only synchronous call between services: look the event up in Catalog (it must exist and not have started).
/// The address "https+http://catalog" is resolved by Aspire (service discovery); the client already carries
/// the retries and circuit breaker from ServiceDefaults.
/// </summary>
public class CatalogClient(HttpClient http)
{
    /// <summary>Returns the event, or null if it does not exist.</summary>
    public async Task<EventResponse?> GetEventAsync(string code, CancellationToken ct)
    {
        using var response = await http.GetAsync($"/v1/events/{Uri.EscapeDataString(code)}", ct);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<EventResponse>(ct);
    }
}
