using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FunEvents.Messaging;

/// <summary>Adds messages to the outbox. Nothing is persisted until <see cref="IUnitOfWork.SaveChangesAsync"/>.</summary>
public interface IOutbox
{
    void Add<TMessage>(string destination, TMessage message) where TMessage : notnull;
}

/// <summary>
/// Commits everything added through the repositories and the outbox in ONE transaction.
/// Message handlers never call it: the consumer does. HTTP endpoints call it once per use case.
/// </summary>
public interface IUnitOfWork
{
    Task SaveChangesAsync(CancellationToken ct);
}

/// <summary>The only implementation: it wraps the service's DbContext so nobody else has to see it.</summary>
internal sealed class EfUnitOfWork<TDbContext>(TDbContext db) : IUnitOfWork, IOutbox where TDbContext : DbContext
{
    public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
    public void Add<TMessage>(string destination, TMessage message) where TMessage : notnull =>
        db.AddToOutbox(destination, message);
}

public static class UnitOfWorkExtensions
{
    /// <summary>Registers IUnitOfWork and IOutbox on top of the service's DbContext (same scoped instance).</summary>
    public static IServiceCollection AddUnitOfWork<TDbContext>(this IServiceCollection services)
        where TDbContext : DbContext
    {
        services.AddScoped<EfUnitOfWork<TDbContext>>();
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<EfUnitOfWork<TDbContext>>());
        services.AddScoped<IOutbox>(sp => sp.GetRequiredService<EfUnitOfWork<TDbContext>>());
        return services;
    }
}
