using System.Net;
using System.Net.Http.Json;
using FunEvents.Contracts;

namespace FunEvents.IntegrationTests;

/// <summary>Talks to the system the way any client does: only through the gateway.</summary>
public sealed class ApiClient(HttpClient http)
{
    public async Task<(HttpResponseMessage Response, ReservationResponse? Body)> ReserveAsync(string eventCode, string userCode, int quantity, string? traceParent = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/v1/events/{eventCode}/reservations")
        {
            Content = JsonContent.Create(new CreateReservationRequest(userCode, quantity)),
        };
        if (traceParent is not null) request.Headers.Add("traceparent", traceParent);
        var response = await http.SendAsync(request);
        var body = response.StatusCode == HttpStatusCode.Accepted ? await response.Content.ReadFromJsonAsync<ReservationResponse>() : null;
        return (response, body);
    }

    public async Task<ReservationResponse> GetReservationAsync(Guid id) =>
        (await http.GetFromJsonAsync<ReservationResponse>($"/v1/reservations/{id}"))!;

    public async Task<HttpStatusCode> GetReservationStatusAsync(Guid id)
    {
        using var response = await http.GetAsync($"/v1/reservations/{id}");
        return response.StatusCode;
    }

    public async Task<HttpStatusCode> GetEventStatusAsync(string code)
    {
        try { using var response = await http.GetAsync($"/v1/events/{code}"); return response.StatusCode; }
        catch (HttpRequestException) { return HttpStatusCode.ServiceUnavailable; }
    }

    public async Task<int?> GetAvailabilityAsync(string code)
    {
        try
        {
            using var response = await http.GetAsync($"/v1/events/{code}/availability");
            if (!response.IsSuccessStatusCode) return null;
            return (await response.Content.ReadFromJsonAsync<AvailabilityResponse>())!.Available;
        }
        catch (HttpRequestException) { return null; }
    }

    /// <summary>Waits until the reservation leaves Pending (confirmation is asynchronous).</summary>
    public async Task<ReservationResponse> WaitForFinalStatusAsync(Guid id, TimeSpan? timeout = null)
    {
        ReservationResponse? last = null;
        await Eventually.TrueAsync(async () =>
        {
            last = await GetReservationAsync(id);
            return last.Status != "Pending";
        }, timeout);
        return last!;
    }
}
