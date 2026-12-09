using System.Net;

namespace FunEvents.Reservations.Api.Clients;

/// <summary>
/// The only synchronous call between services: check that the event exists in Catalog.
/// The address "https+http://catalog" is resolved by Aspire (service discovery); the client already carries
/// the retries and circuit breaker from ServiceDefaults.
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
