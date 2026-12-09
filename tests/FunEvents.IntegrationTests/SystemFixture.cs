using System.Net;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using Microsoft.Data.SqlClient;

namespace FunEvents.IntegrationTests;

/// <summary>
/// Starts the WHOLE system once (SQL Server, Service Bus emulator, the three services, both relays and the
/// gateway) through the real AppHost, and shares it with every test. It needs Docker.
/// </summary>
public sealed class SystemFixture : IAsyncLifetime
{
    private DistributedApplication _app = null!;

    public ApiClient Api { get; private set; } = null!;
    public string ReservationsDb { get; private set; } = "";
    public string InventoryDb { get; private set; } = "";

    public async Task InitializeAsync()
    {
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Program>();
        _app = await builder.BuildAsync();

        using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(6));
        await _app.StartAsync(cts.Token);

        foreach (var name in new[] { "catalog", "inventory", "reservations", "gateway" })
            await _app.ResourceNotifications.WaitForResourceAsync(name, KnownResourceStates.Running, cts.Token);

        Api = new ApiClient(_app.CreateHttpClient("gateway"));
        ReservationsDb = (await _app.GetConnectionStringAsync("reservationsdb", cts.Token))!;
        InventoryDb = (await _app.GetConnectionStringAsync("inventorydb", cts.Token))!;

        // "Running" does not mean "ready": wait until each service answers through the gateway.
        await Eventually.TrueAsync(async () => (await Api.GetEventStatusAsync("ROCK2026")) == HttpStatusCode.OK, cts.Token);
        await Eventually.TrueAsync(async () => (await Api.GetAvailabilityAsync("ROCK2026")) is not null, cts.Token);
        await Eventually.TrueAsync(async () => (await Api.GetReservationStatusAsync(Guid.NewGuid())) == HttpStatusCode.NotFound, cts.Token);
    }

    public async Task DisposeAsync()
    {
        await _app.DisposeAsync();
    }

    public async Task<int> ScalarAsync(string connectionString, string sql)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    public async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}

/// <summary>All tests share one running system, and run one at a time because they share its data.</summary>
[CollectionDefinition(Name)]
public class SystemCollection : ICollectionFixture<SystemFixture>
{
    public const string Name = "System";
}
