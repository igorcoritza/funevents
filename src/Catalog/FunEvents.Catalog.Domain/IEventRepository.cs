namespace FunEvents.Catalog.Domain;

public interface IEventRepository
{
    /// <summary>Read-only lookup by (normalized) event code.</summary>
    Task<Event?> GetByCodeAsync(string code, CancellationToken ct);
}
