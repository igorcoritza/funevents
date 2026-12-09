namespace FunEvents.IntegrationTests;

/// <summary>Polls a condition until it holds. The system is asynchronous (queues), so tests wait instead of sleeping.</summary>
public static class Eventually
{
    public static async Task TrueAsync(Func<Task<bool>> condition, CancellationToken ct = default) =>
        await TrueAsync(condition, TimeSpan.FromSeconds(90), ct);

    public static async Task TrueAsync(Func<Task<bool>> condition, TimeSpan? timeout, CancellationToken ct = default)
    {
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(90));
        while (true)
        {
            try { if (await condition()) return; }
            catch (Exception) when (DateTime.UtcNow < deadline) { /* the service may not be ready yet */ }

            if (DateTime.UtcNow >= deadline) throw new TimeoutException("The condition was not met in time.");
            await Task.Delay(500, ct);
        }
    }
}
