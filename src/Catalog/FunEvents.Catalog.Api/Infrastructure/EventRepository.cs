using FunEvents.Catalog.Domain;
using Microsoft.EntityFrameworkCore;

namespace FunEvents.Catalog.Api.Infrastructure;

public class EventRepository(CatalogDbContext db) : IEventRepository
{
    public Task<Event?> GetByCodeAsync(string code, CancellationToken ct) =>
        db.Events.AsNoTracking().SingleOrDefaultAsync(e => e.Code == code, ct);
}
